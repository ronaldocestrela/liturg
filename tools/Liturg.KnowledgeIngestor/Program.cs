using System.Globalization;
using System.Text.Json;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Infrastructure;
using Liturg.Modules.Assistant.Infrastructure.Ai;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using BibleIngestion = Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Infrastructure;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

return await KnowledgeIngestorCli.RunAsync(args);

/// <summary>
/// Utilitário CLI administrativo para validação, ingestão idempotente e avaliação de recuperação da base RAG do LITURG (ADR-0037).
/// </summary>
public static class KnowledgeIngestorCli
{
  /// <summary>
  /// Ponto de entrada do utilitário CLI (<c>validate</c>, <c>ingest</c>, <c>ingest-bible</c> e <c>eval</c>).
  /// </summary>
  /// <param name="args">Argumentos de linha de comando.</param>
  /// <returns>Código de saída do processo (<c>0</c> em sucesso).</returns>
  public static async Task<int> RunAsync(string[] args)
  {
    if (args.Length == 0 || args[0] is "-h" or "--help")
    {
      PrintUsage();
      return 0;
    }

    var command = args[0].Trim().ToLowerInvariant();
    var options = ParseArguments(args.Skip(1).ToArray());

    return command switch
    {
      "validate" => await RunValidateAsync(options),
      "ingest" => await RunIngestAsync(options),
      "ingest-bible" => await RunIngestBibleAsync(options),
      "eval" => await RunEvalAsync(options),
      _ => Fail($"Comando desconhecido: '{command}'. Use validate, ingest, ingest-bible ou eval.")
    };
  }

  private static async Task<int> RunValidateAsync(Dictionary<string, string?> options)
  {
    var catechism = await LoadOptionalJsonAsync<CatechismCorpusDocument>(GetOption(options, "--catechism"));
    var bible = await LoadOptionalJsonAsync<BibleCorpusDocument>(GetOption(options, "--bible"));

    if (catechism is null && bible is null)
    {
      return Fail("Informe ao menos --bible <arquivo.json> ou --catechism <arquivo.json>.");
    }

    var validator = new ValidateKnowledgeCorpusQuery();
    var result = validator.Execute(catechism, bible);
    if (result.IsFailure)
    {
      return Fail($"Falha na validação [{result.Error.Code}]: {result.Error.Message}");
    }

    var report = result.Value;
    Console.WriteLine("Validação estrutural concluída com sucesso:");
    Console.WriteLine($"  CIC:    {report.CatechismParagraphCount} parágrafos -> {report.CatechismChunkCount} chunks (ausentes no intervalo 1..2865: {report.MissingCatechismParagraphs.Count})");
    Console.WriteLine($"  Bíblia: {report.BibleBookCount} livros -> {report.BibleChunkCount} chunks (ausentes do cânon de 73 livros: {report.MissingBibleBooks.Count})");
    Console.WriteLine($"  Corpus oficial completo: {(report.IsCompleteOfficialCorpus ? "SIM" : "PARCIAL")}");
    return 0;
  }

  private static async Task<int> RunIngestAsync(Dictionary<string, string?> options)
  {
    var catechism = await LoadOptionalJsonAsync<CatechismCorpusDocument>(GetOption(options, "--catechism"));
    var bible = await LoadOptionalJsonAsync<BibleCorpusDocument>(GetOption(options, "--bible"));

    if (catechism is null && bible is null)
    {
      return Fail("Informe ao menos --bible <arquivo.json> ou --catechism <arquivo.json>.");
    }

    var dryRun = options.ContainsKey("--dry-run");
    var prune = options.ContainsKey("--prune");

    await using var provider = BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();

    var dbContext = scope.ServiceProvider.GetService<AssistantDbContext>();
    if (dbContext is null)
    {
      return Fail("ConnectionStrings:Liturg não configurada. Defina a variável de ambiente ou o arquivo .env.");
    }

    await dbContext.Database.MigrateAsync();

    var command = scope.ServiceProvider.GetRequiredService<IngestKnowledgeCorpusCommand>();
    var result = await command.ExecuteAsync(
      new IngestKnowledgeCorpusRequest(
        Catechism: catechism,
        Bible: bible,
        DryRun: dryRun,
        PruneObsolete: prune));

    if (result.IsFailure)
    {
      return Fail($"Falha na ingestão [{result.Error.Code}]: {result.Error.Message}");
    }

    var report = result.Value;
    Console.WriteLine(report.DryRun ? "Simulação de ingestão (dry-run) concluída:" : "Ingestão concluída com sucesso:");
    Console.WriteLine($"  Modelo de embedding: {report.EmbeddingModel}");
    Console.WriteLine($"  Total de chunks:     {report.TotalDrafts}");
    Console.WriteLine($"  Inseridos/Atualiz.:  {report.InsertedOrUpdated}");
    Console.WriteLine($"  Pulados (inalter.):  {report.SkippedUnchanged}");
    Console.WriteLine($"  Obsoletos removidos: {report.DeletedObsolete}");
    return 0;
  }

  private static async Task<int> RunIngestBibleAsync(Dictionary<string, string?> options)
  {
    var biblePath = GetOption(options, "--bible");
    if (string.IsNullOrWhiteSpace(biblePath))
    {
      return Fail("Informe --bible <arquivo.json>.");
    }

    if (!File.Exists(biblePath))
    {
      return Fail($"Arquivo não encontrado: {biblePath}");
    }

    BibleIngestion.BibleCorpusDocument document;
    await using (var stream = File.OpenRead(biblePath))
    {
      var parseResult = await BibleIngestion.BibleCorpusJsonSerializer.DeserializeAsync(stream);
      if (parseResult.IsFailure)
      {
        return Fail($"Falha ao ler JSON da Bíblia [{parseResult.Error.Code}]: {parseResult.Error.Message}");
      }

      document = parseResult.Value;
    }

    var dryRun = options.ContainsKey("--dry-run");

    await using var provider = BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();

    var dbContext = scope.ServiceProvider.GetService<BibleDbContext>();
    if (dbContext is null)
    {
      return Fail("ConnectionStrings:Liturg não configurada. Defina a variável de ambiente ou o arquivo .env.");
    }

    await dbContext.Database.MigrateAsync();

    var command = scope.ServiceProvider.GetRequiredService<BibleIngestion.IngestBibleCorpusCommand>();
    var result = await command.ExecuteAsync(new BibleIngestion.IngestBibleCorpusRequest(document, DryRun: dryRun));

    if (result.IsFailure)
    {
      return Fail($"Falha na ingestão da Bíblia [{result.Error.Code}]: {result.Error.Message}");
    }

    var report = result.Value;
    Console.WriteLine(report.DryRun
      ? "Simulação de ingestão bíblica (dry-run) concluída:"
      : "Ingestão do texto bíblico concluída com sucesso:");
    Console.WriteLine($"  Versão do corpus:      {report.CorpusVersion}");
    Console.WriteLine($"  Tradução:              {report.TranslationName}");
    Console.WriteLine($"  Livros canônicos:      {report.TotalBooks}");
    Console.WriteLine($"  Capítulos canônicos:   {report.TotalChapters}");
    Console.WriteLine($"  Versículos totais:     {report.TotalVerses}");
    Console.WriteLine($"  Capítulos inseridos:   {report.InsertedChapters}");
    Console.WriteLine($"  Capítulos atualizados: {report.UpdatedChapters}");
    Console.WriteLine($"  Pulados (inalterados): {report.SkippedUnchangedChapters}");
    return 0;
  }

  private static async Task<int> RunEvalAsync(Dictionary<string, string?> options)
  {
    var datasetPath = GetOption(options, "--dataset") ?? "docs/assistant/retrieval-eval-dataset.json";
    var cases = await LoadOptionalJsonAsync<List<RetrievalEvalCase>>(datasetPath);
    if (cases is null || cases.Count == 0)
    {
      return Fail($"Dataset de avaliação não encontrado ou vazio em '{datasetPath}'.");
    }

    int? topK = int.TryParse(GetOption(options, "--top-k"), out var parsedTopK) ? parsedTopK : null;
    double? threshold = double.TryParse(
      GetOption(options, "--threshold"),
      NumberStyles.Float,
      CultureInfo.InvariantCulture,
      out var parsedThreshold)
      ? parsedThreshold
      : null;

    await using var provider = BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();

    var dbContext = scope.ServiceProvider.GetService<AssistantDbContext>();
    if (dbContext is null)
    {
      return Fail("ConnectionStrings:Liturg não configurada. Defina a variável de ambiente ou o arquivo .env.");
    }

    var evalCommand = scope.ServiceProvider.GetRequiredService<EvaluateKnowledgeRetrievalCommand>();
    var result = await evalCommand.ExecuteAsync(cases, topK, threshold);
    if (result.IsFailure)
    {
      return Fail($"Falha na avaliação [{result.Error.Code}]: {result.Error.Message}");
    }

    var report = result.Value;
    Console.WriteLine($"Retrieval Eval concluído ({report.TotalCases} perguntas):");
    Console.WriteLine($"  Recall@K:                   {report.RecallAtK:P1}");
    Console.WriteLine($"  MRR:                        {report.MeanReciprocalRank:F3}");
    Console.WriteLine($"  Precisão referência exata:  {report.ExactReferenceAccuracy:P1}");
    Console.WriteLine($"  Abstenção fora de escopo:   {report.OutOfScopeAbstentionRate:P1}");

    var failures = report.Results.Where(r => !r.Passed).ToArray();
    if (failures.Length > 0)
    {
      Console.WriteLine($"  Casos com falha ({failures.Length}): {string.Join(", ", failures.Select(f => f.Id))}");
    }

    return 0;
  }

  private static ServiceProvider BuildServiceProvider()
  {
    var configuration = new ConfigurationBuilder()
      .AddJsonFile("src/Host/Liturg.ApiHost/appsettings.json", optional: true)
      .AddJsonFile("src/Host/Liturg.ApiHost/appsettings.Development.json", optional: true)
      .AddAssistantDotEnv(Directory.GetCurrentDirectory())
      .AddEnvironmentVariables()
      .Build();

    var services = new ServiceCollection();
    services.AddAssistantInfrastructure(configuration);
    services.AddBibleInfrastructure(configuration);
    return services.BuildServiceProvider();
  }

  private static async Task<T?> LoadOptionalJsonAsync<T>(string? path) where T : class
  {
    if (string.IsNullOrWhiteSpace(path))
    {
      return null;
    }

    if (!File.Exists(path))
    {
      throw new FileNotFoundException($"Arquivo não encontrado: {path}", path);
    }

    await using var stream = File.OpenRead(path);
    return await JsonSerializer.DeserializeAsync<T>(stream, CorpusJsonSerializer.DefaultOptions);
  }

  private static Dictionary<string, string?> ParseArguments(string[] args)
  {
    var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length; i++)
    {
      var current = args[i];
      if (!current.StartsWith("--", StringComparison.Ordinal))
      {
        continue;
      }

      if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
      {
        map[current] = args[i + 1];
        i++;
      }
      else
      {
        map[current] = null;
      }
    }

    return map;
  }

  private static string? GetOption(Dictionary<string, string?> options, string key) =>
    options.TryGetValue(key, out var value) ? value : null;

  private static int Fail(string message)
  {
    Console.Error.WriteLine(message);
    return 1;
  }

  private static void PrintUsage()
  {
    Console.WriteLine("Uso: dotnet run --project tools/Liturg.KnowledgeIngestor -- <comando> [opções]");
    Console.WriteLine("Comandos:");
    Console.WriteLine("  validate     --bible <path> --catechism <path>");
    Console.WriteLine("  ingest       --bible <path> --catechism <path> [--dry-run] [--prune]");
    Console.WriteLine("  ingest-bible --bible <path> [--dry-run]");
    Console.WriteLine("  eval         --dataset <path> [--top-k 6] [--threshold 0.72]");
  }
}
