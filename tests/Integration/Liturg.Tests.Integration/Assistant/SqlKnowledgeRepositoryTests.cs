using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.Modules.Assistant.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Tests.Integration.Assistant;

/// <summary>
/// Valida persistência vetorial nativa VECTOR(1536), lookup exato e busca por distância de cosseno no SQL Server 2025 (ADR-0033).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class SqlKnowledgeRepositoryTests(SqlServerFixture sql)
{
  private AssistantDbContext CreateDbContext()
  {
    var options = new DbContextOptionsBuilder<AssistantDbContext>()
      .UseSqlServer(
        sql.ConnectionString,
        s => s.MigrationsAssembly(typeof(AssistantDbContext).Assembly.GetName().Name))
      .Options;
    return new AssistantDbContext(options);
  }

  /// <summary>
  /// Garante que a migration cria a tabela vetorial, persiste chunks idempotentemente e retorna lookup exato + VECTOR_DISTANCE.
  /// </summary>
  [Fact]
  public async Task Upsert_exact_lookup_and_cosine_vector_search_work_against_sql_server_2025()
  {
    await using var db = CreateDbContext();
    await db.Database.MigrateAsync();

    var chunkRepo = new SqlKnowledgeChunkRepository(db);
    var searchRepo = new SqlKnowledgeSearchRepository(db);

    var version = $"it-{Guid.NewGuid():N}"[..16];
    const string model = "it-embed-1536";

    var cicDraft = CatechismChunker.Chunk(
      version,
      [
        new CatechismParagraphInput(
          1324,
          "Segunda Parte",
          "Segunda Seção",
          "Capítulo I",
          "Artigo 3",
          "A Eucaristia é fonte e ápice de toda a vida cristã.")
      ]).Value[0];

    var bibleDraft = BibleChunker.Chunk(
      version,
      [
        new BibleBookInput(
          "2Mc",
          [
            new BibleChapterInput(
              12,
              [new BibleVerseInput(46, "É santo e salutar o pensamento de rezar pelos mortos.")])
          ])
      ],
      BibleChunkingOptions.Default).Value[0];

    // Vetores ortogonais de dimensão 1536 para validar distância de cosseno determinística no SQL Server 2025.
    var eucharistVector = CreateUnitBasisVector(1536, index: 0);
    var prayersForDeadVector = CreateUnitBasisVector(1536, index: 1);
    var now = DateTimeOffset.UtcNow;

    var cicChunk = KnowledgeChunk.Create(cicDraft, model, eucharistVector, 1536, now).Value;
    var bibleChunk = KnowledgeChunk.Create(bibleDraft, model, prayersForDeadVector, 1536, now).Value;

    // 1. Upsert inicial
    var upsertFirst = await chunkRepo.UpsertBatchAsync([cicChunk, bibleChunk]);
    Assert.True(upsertFirst.IsSuccess);
    Assert.Equal(2, upsertFirst.Value);

    // 2. Consulta de hashes para idempotência
    var cicHashes = await chunkRepo.GetExistingHashesAsync(KnowledgeSourceType.Catechism, version, model);
    Assert.True(cicHashes.TryGetValue("cic:1324", out var savedHash));
    Assert.Equal(cicChunk.ContentHash, savedHash);

    // 3. Re-upsert idempotente não duplica registros
    var upsertSecond = await chunkRepo.UpsertBatchAsync([cicChunk]);
    Assert.True(upsertSecond.IsSuccess);

    // 4. Camada 1: Lookup exato CIC
    var cicLookup = await searchRepo.FindByCatechismParagraphsAsync(1324, 1324);
    Assert.True(cicLookup.IsSuccess);
    Assert.Contains(cicLookup.Value, h => h.CanonicalReference == "CIC, n. 1324" && h.MatchKind == KnowledgeMatchKind.ExactReference);

    // 5. Camada 1: Lookup exato Bíblia (deuterocanônico 2Mc 12,46)
    var bibleLookup = await searchRepo.FindByBibleReferenceAsync("2Mc", 12, 46, 46);
    Assert.True(bibleLookup.IsSuccess);
    Assert.Contains(bibleLookup.Value, h => h.CanonicalReference == "2Mc 12,46" && h.MatchKind == KnowledgeMatchKind.ExactReference);

    // 6. Camada 2: Busca vetorial nativa VECTOR_DISTANCE('cosine', ...)
    var vectorHits = await searchRepo.SearchByVectorAsync(eucharistVector, model, topK: 5, minimumSimilarity: 0.90);
    Assert.True(vectorHits.IsSuccess);
    Assert.Contains(vectorHits.Value, h => h.ChunkId == cicChunk.Id && h.RelevanceScore >= 0.99);
    Assert.DoesNotContain(vectorHits.Value, h => h.ChunkId == bibleChunk.Id);

    // 7. Isolamento por EmbeddingModel impede comparar vetores de modelos diferentes
    var otherModelHits = await searchRepo.SearchByVectorAsync(eucharistVector, "outro-modelo", topK: 5, minimumSimilarity: 0.50);
    Assert.True(otherModelHits.IsSuccess);
    Assert.Empty(otherModelHits.Value);

    // 8. Limpeza dos registros de teste via DeleteObsoleteAsync
    var cleanupCic = await chunkRepo.DeleteObsoleteAsync(KnowledgeSourceType.Catechism, version, []);
    var cleanupBible = await chunkRepo.DeleteObsoleteAsync(KnowledgeSourceType.Bible, version, []);
    Assert.True(cleanupCic.IsSuccess);
    Assert.True(cleanupBible.IsSuccess);
    Assert.Equal(1, cleanupCic.Value);
    Assert.Equal(1, cleanupBible.Value);
  }

  private static float[] CreateUnitBasisVector(int dimensions, int index)
  {
    var vector = new float[dimensions];
    vector[index] = 1.0f;
    return vector;
  }
}
