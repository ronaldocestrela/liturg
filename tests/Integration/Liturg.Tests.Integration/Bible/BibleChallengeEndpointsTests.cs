using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Modules.Bible.Api;
using Liturg.Modules.Bible.Application.Ingestion;
using Liturg.Modules.Bible.Domain;
using Liturg.Modules.Bible.Infrastructure.Persistence;
using Liturg.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Integration.Bible;

/// <summary>
/// Testes de integração HTTP ponta a ponta das Minimal APIs do Desafio da Bíblia em 1 Ano (<c>/api/v1/biblia/*</c>)
/// contra SQL Server 2025 via Testcontainers (ADRs 0052 e 0053).
/// </summary>
[Collection(nameof(SqlIntegrationCollection))]
public sealed class BibleChallengeEndpointsTests : IAsyncLifetime
{
  private readonly SqlServerFixture _sql;
  private readonly LiturgWebApplicationFactory _factory;
  private readonly HttpClient _client;
  private readonly List<Guid> _createdCycleIds = [];

  /// <summary>
  /// Inicializa o host de integração compartilhado com o container SQL Server 2025.
  /// </summary>
  public BibleChallengeEndpointsTests(SqlServerFixture sql)
  {
    _sql = sql;
    _factory = new LiturgWebApplicationFactory(sql);
    _client = _factory.CreateClient();
  }

  /// <inheritdoc />
  public async Task InitializeAsync()
  {
    await EnsureRealBibleCorpusSeededAsync(_factory.Services);
  }

  /// <inheritdoc />
  public async Task DisposeAsync()
  {
    if (_createdCycleIds.Count > 0)
    {
      using var scope = _factory.Services.CreateScope();
      var db = scope.ServiceProvider.GetRequiredService<BibleDbContext>();
      await db.ChallengeCycles
        .Where(c => _createdCycleIds.Contains(c.Id))
        .ExecuteDeleteAsync();
    }

    _client.Dispose();
    await _factory.DisposeAsync();
  }

  /// <summary>
  /// Garante que todas as 10 rotas de <c>/api/v1/biblia/*</c> retornam <c>401 Unauthorized</c> sem JWT.
  /// </summary>
  [Fact]
  public async Task All_ten_bible_routes_return_401_without_jwt()
  {
    using var anonClient = _factory.CreateClient();

    var requests = new Func<Task<HttpResponseMessage>>[]
    {
      () => anonClient.GetAsync("/api/v1/biblia/desafio"),
      () => anonClient.PostAsJsonAsync("/api/v1/biblia/desafio/iniciar", new StartBibleChallengeRequest()),
      () => anonClient.PostAsJsonAsync("/api/v1/biblia/desafio/reiniciar", new RestartBibleChallengeRequest()),
      () => anonClient.GetAsync("/api/v1/biblia/desafio/cronograma"),
      () => anonClient.GetAsync("/api/v1/biblia/desafio/dias/1"),
      () => anonClient.PutAsJsonAsync("/api/v1/biblia/desafio/capitulos/1", new SetChapterCompletionRequest(true)),
      () => anonClient.PostAsJsonAsync("/api/v1/biblia/desafio/dias/1/concluir", new CompleteChallengeDayRequest()),
      () => anonClient.PostAsJsonAsync("/api/v1/biblia/desafio/recalcular", new RecalculateBibleChallengePaceRequest()),
      () => anonClient.GetAsync("/api/v1/biblia/desafio/ciclos"),
      () => anonClient.GetAsync("/api/v1/biblia/capitulos/1")
    };

    foreach (var send in requests)
    {
      using var response = await send();
      Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
  }

  /// <summary>
  /// Valida o fluxo completo ponta a ponta: estado inicial sem ciclo, início, bloqueio de duplicidade,
  /// isolamento entre contas, cronograma paginado/filtrado, leitura em lote do dia, marcação/desmarcação idempotente,
  /// conclusão de dia, reinício, histórico e cabeçalhos <c>Cache-Control: no-store</c>.
  /// </summary>
  [Fact]
  public async Task Full_challenge_lifecycle_isolation_and_no_store_headers()
  {
    var tokenA = await RegisterAndGetAccessTokenAsync(_client, "bible-flow-a");
    using var clientA = CreateAuthenticatedClient(_factory, tokenA);

    var tokenB = await RegisterAndGetAccessTokenAsync(_client, "bible-flow-b");
    using var clientB = CreateAuthenticatedClient(_factory, tokenB);

    // 1. Estado inicial sem ciclo ativo.
    var initialGet = await clientA.GetAsync("/api/v1/biblia/desafio");
    Assert.Equal(HttpStatusCode.OK, initialGet.StatusCode);
    AssertNoStore(initialGet);
    var initialState = await initialGet.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    Assert.NotNull(initialState);
    Assert.False(initialState.HasActiveChallenge);
    Assert.Equal(0, initialState.PreviousCyclesCount);

    // 2. Inicia ciclo com data configurada.
    var startDate = new DateOnly(2026, 4, 1);
    var startResponse = await clientA.PostAsJsonAsync(
      "/api/v1/biblia/desafio/iniciar",
      new StartBibleChallengeRequest(StartDate: startDate, ReferenceDate: startDate));
    Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);
    Assert.Equal("/api/v1/biblia/desafio", startResponse.Headers.Location?.OriginalString);
    AssertNoStore(startResponse);

    var started = await startResponse.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    Assert.NotNull(started);
    Assert.True(started.HasActiveChallenge);
    Assert.NotNull(started.ActiveCycle);
    _createdCycleIds.Add(started.ActiveCycle.Id);
    Assert.Equal(startDate, started.ActiveCycle.StartDate);
    Assert.Equal(startDate.AddDays(364), started.ActiveCycle.TargetEndDate);
    Assert.Equal(BibleModule.ExpectedBookCount, started.BookProgress.Count);
    Assert.Equal(2, started.TestamentProgress.Count);
    Assert.Equal(46, started.TestamentProgress.Single(t => t.Testament == "OldTestament").TotalBooks);
    Assert.Equal(27, started.TestamentProgress.Single(t => t.Testament == "NewTestament").TotalBooks);

    // 3. Tentativa duplicada de iniciar retorna 422 ProblemDetails.
    var duplicateStart = await clientA.PostAsJsonAsync(
      "/api/v1/biblia/desafio/iniciar",
      new StartBibleChallengeRequest(StartDate: startDate, ReferenceDate: startDate));
    Assert.Equal(HttpStatusCode.UnprocessableEntity, duplicateStart.StatusCode);
    Assert.Equal("application/problem+json", duplicateStart.Content.Headers.ContentType?.MediaType);
    using (var dupDoc = JsonDocument.Parse(await duplicateStart.Content.ReadAsStringAsync()))
    {
      Assert.Equal(BibleErrors.ActiveCycleAlreadyExists.Code, dupDoc.RootElement.GetProperty("code").GetString());
    }

    // 4. Isolamento: usuário B não vê o ciclo do usuário A.
    var userBGet = await clientB.GetAsync("/api/v1/biblia/desafio");
    Assert.Equal(HttpStatusCode.OK, userBGet.StatusCode);
    var userBState = await userBGet.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    Assert.NotNull(userBState);
    Assert.False(userBState.HasActiveChallenge);

    // 5. Cronograma paginado e filtrado por pendentes.
    var scheduleResponse = await clientA.GetAsync("/api/v1/biblia/desafio/cronograma?page=1&pageSize=10&status=pendentes");
    Assert.Equal(HttpStatusCode.OK, scheduleResponse.StatusCode);
    AssertNoStore(scheduleResponse);
    var schedule = await scheduleResponse.Content.ReadFromJsonAsync<BibleChallengeScheduleResponse>();
    Assert.NotNull(schedule);
    Assert.Equal(BibleModule.DefaultPlanDays, schedule.TotalDays);
    Assert.Equal(10, schedule.Days.Count);
    Assert.Equal("pendentes", schedule.StatusFilter);

    // 6. Leitura completa em lote do Dia 1.
    var day1Response = await clientA.GetAsync("/api/v1/biblia/desafio/dias/1");
    Assert.Equal(HttpStatusCode.OK, day1Response.StatusCode);
    AssertNoStore(day1Response);
    var day1 = await day1Response.Content.ReadFromJsonAsync<BibleDayReadingResponse>();
    Assert.NotNull(day1);
    Assert.Equal(1, day1.DayNumber);
    Assert.False(day1.IsCompleted);
    Assert.NotEmpty(day1.Chapters);
    Assert.All(day1.Chapters, ch => Assert.NotEmpty(ch.Chapter.Verses));

    // 7. Marcação, idempotência e desmarcação de capítulo individual.
    var firstChapterIdx = day1.Chapters[0].Chapter.CanonicalIndex;
    var markRes = await clientA.PutAsJsonAsync(
      $"/api/v1/biblia/desafio/capitulos/{firstChapterIdx}",
      new SetChapterCompletionRequest(true, startDate));
    Assert.Equal(HttpStatusCode.OK, markRes.StatusCode);
    AssertNoStore(markRes);
    var markDto = await markRes.Content.ReadFromJsonAsync<ChapterCompletionUpdateResponse>();
    Assert.NotNull(markDto);
    Assert.True(markDto.IsCompleted);
    Assert.Equal(1, markDto.CompletedChapters);

    var markRepeatRes = await clientA.PutAsJsonAsync(
      $"/api/v1/biblia/desafio/capitulos/{firstChapterIdx}",
      new SetChapterCompletionRequest(true, startDate));
    Assert.Equal(HttpStatusCode.OK, markRepeatRes.StatusCode);
    var markRepeatDto = await markRepeatRes.Content.ReadFromJsonAsync<ChapterCompletionUpdateResponse>();
    Assert.Equal(1, markRepeatDto!.CompletedChapters);

    var unmarkRes = await clientA.PutAsJsonAsync(
      $"/api/v1/biblia/desafio/capitulos/{firstChapterIdx}",
      new SetChapterCompletionRequest(false, startDate));
    Assert.Equal(HttpStatusCode.OK, unmarkRes.StatusCode);
    var unmarkDto = await unmarkRes.Content.ReadFromJsonAsync<ChapterCompletionUpdateResponse>();
    Assert.False(unmarkDto!.IsCompleted);
    Assert.Equal(0, unmarkDto.CompletedChapters);

    // Re-marca o primeiro capítulo e conclui o restante do Dia 1 via atalho transacional.
    var remarkRes = await clientA.PutAsJsonAsync(
      $"/api/v1/biblia/desafio/capitulos/{firstChapterIdx}",
      new SetChapterCompletionRequest(true, startDate));
    Assert.Equal(HttpStatusCode.OK, remarkRes.StatusCode);

    var completeDayRes = await clientA.PostAsJsonAsync(
      "/api/v1/biblia/desafio/dias/1/concluir",
      new CompleteChallengeDayRequest(startDate));
    Assert.Equal(HttpStatusCode.OK, completeDayRes.StatusCode);
    AssertNoStore(completeDayRes);
    var completeDayDto = await completeDayRes.Content.ReadFromJsonAsync<CompleteChallengeDayResponse>();
    Assert.NotNull(completeDayDto);
    Assert.True(completeDayDto.DayJustCompleted);
    Assert.Equal(day1.Chapters.Count - 1, completeDayDto.NewlyCompletedChapterIndices.Count);
    Assert.Equal(day1.Chapters.Count, completeDayDto.CompletedChapters);

    // Repetir conclusão do Dia 1 é idempotente.
    var completeDayRepeat = await clientA.PostAsJsonAsync(
      "/api/v1/biblia/desafio/dias/1/concluir",
      new CompleteChallengeDayRequest(startDate));
    Assert.Equal(HttpStatusCode.OK, completeDayRepeat.StatusCode);
    var completeDayRepeatDto = await completeDayRepeat.Content.ReadFromJsonAsync<CompleteChallengeDayResponse>();
    Assert.False(completeDayRepeatDto!.DayJustCompleted);
    Assert.Empty(completeDayRepeatDto.NewlyCompletedChapterIndices);

    // 8. Estado consolidado reflete progresso e streak.
    var afterProgress = await clientA.GetFromJsonAsync<ActiveBibleChallengeResponse>(
      $"/api/v1/biblia/desafio?referenceDate={startDate:yyyy-MM-dd}");
    Assert.NotNull(afterProgress);
    Assert.Equal(day1.Chapters.Count, afterProgress.ActiveCycle!.CompletedChapters);
    Assert.Equal(1, afterProgress.Pace!.CompletedDays);
    Assert.True(afterProgress.Pace.CurrentStreakDays >= 1);
    Assert.NotNull(afterProgress.AchievementsSummary);
    Assert.Equal(1, afterProgress.AchievementsSummary.TotalCompletedDays);
    Assert.True(afterProgress.AchievementsSummary.LongestStreakDays >= 1);

    // 9. Reinício arquiva o ciclo ativo e cria novo ciclo preservando o resumo acumulado all-time.
    var restartDate = startDate.AddDays(10);
    var restartRes = await clientA.PostAsJsonAsync(
      "/api/v1/biblia/desafio/reiniciar",
      new RestartBibleChallengeRequest(StartDate: restartDate, ReferenceDate: restartDate));
    Assert.Equal(HttpStatusCode.Created, restartRes.StatusCode);
    AssertNoStore(restartRes);
    var restarted = await restartRes.Content.ReadFromJsonAsync<RestartBibleChallengeResponse>();
    Assert.NotNull(restarted);
    Assert.Equal(started.ActiveCycle.Id, restarted.ArchivedCycleId);
    Assert.NotNull(restarted.NewChallenge.ActiveCycle);
    _createdCycleIds.Add(restarted.NewChallenge.ActiveCycle.Id);
    Assert.NotEqual(started.ActiveCycle.Id, restarted.NewChallenge.ActiveCycle.Id);
    Assert.Equal(0, restarted.NewChallenge.ActiveCycle.CompletedChapters);
    Assert.Equal(1, restarted.NewChallenge.AchievementsSummary.TotalCompletedDays);
    Assert.True(restarted.NewChallenge.AchievementsSummary.LongestStreakDays >= 1);

    // 10. Histórico lista ciclo arquivado.
    var cyclesRes = await clientA.GetAsync("/api/v1/biblia/desafio/ciclos");
    Assert.Equal(HttpStatusCode.OK, cyclesRes.StatusCode);
    AssertNoStore(cyclesRes);
    var cycles = await cyclesRes.Content.ReadFromJsonAsync<BibleChallengeCyclesResponse>();
    Assert.NotNull(cycles);
    var archived = Assert.Single(cycles.Cycles);
    Assert.Equal(started.ActiveCycle.Id, archived.Id);
    Assert.Equal("Archived", archived.Status);
    Assert.Equal(day1.Chapters.Count, archived.CompletedChapters);
  }

  /// <summary>
  /// Valida recálculo por compressão com leitura fora de ordem (prévia sem mutação vs aplicação),
  /// erro <c>BibleChallenge.DeadlineExpired</c> quando o prazo venceu sem nova data final,
  /// validação de nova data final anterior à data de referência e extensão válida do prazo.
  /// </summary>
  [Fact]
  public async Task Recalculate_pace_handles_out_of_order_preview_apply_and_expired_deadline()
  {
    var token = await RegisterAndGetAccessTokenAsync(_client, "bible-recalc");
    using var authClient = CreateAuthenticatedClient(_factory, token);

    var startDate = new DateOnly(2026, 1, 1);
    var startRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/iniciar",
      new StartBibleChallengeRequest(StartDate: startDate, ReferenceDate: startDate));
    Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
    var started = await startRes.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    _createdCycleIds.Add(started!.ActiveCycle!.Id);

    // Conclui o Dia 1 e lê também o capítulo 500 fora de ordem.
    Assert.Equal(
      HttpStatusCode.OK,
      (await authClient.PostAsJsonAsync("/api/v1/biblia/desafio/dias/1/concluir", new CompleteChallengeDayRequest(startDate))).StatusCode);
    Assert.Equal(
      HttpStatusCode.OK,
      (await authClient.PutAsJsonAsync("/api/v1/biblia/desafio/capitulos/500", new SetChapterCompletionRequest(true, startDate))).StatusCode);

    // 1. Pré-visualização não muta o banco.
    var previewDate = new DateOnly(2026, 2, 1);
    var previewRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequest(NewTargetEndDate: null, ReferenceDate: previewDate, PreviewOnly: true));
    Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);
    AssertNoStore(previewRes);
    var preview = await previewRes.Content.ReadFromJsonAsync<RecalculatePaceResponse>();
    Assert.NotNull(preview);
    Assert.True(preview.PreviewOnly);
    Assert.Equal(1, preview.ScheduleVersion);
    Assert.Equal(0, preview.RecalculationCount);
    Assert.True(preview.PreservedCompletedDaysCount >= 1);
    Assert.True(preview.MaxChaptersInSingleDay >= 1);

    var afterPreview = await authClient.GetFromJsonAsync<ActiveBibleChallengeResponse>(
      $"/api/v1/biblia/desafio?referenceDate={previewDate:yyyy-MM-dd}");
    Assert.Equal(1, afterPreview!.ActiveCycle!.CurrentScheduleVersion);

    // 2. Aplicação persiste nova versão do cronograma preservando dia concluído e omitindo capítulo 500 dos pendentes.
    var applyRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequest(NewTargetEndDate: null, ReferenceDate: previewDate, PreviewOnly: false));
    Assert.Equal(HttpStatusCode.OK, applyRes.StatusCode);
    var applied = await applyRes.Content.ReadFromJsonAsync<RecalculatePaceResponse>();
    Assert.NotNull(applied);
    Assert.False(applied.PreviewOnly);
    Assert.Equal(2, applied.ScheduleVersion);
    Assert.Equal(1, applied.RecalculationCount);

    var scheduleAfterApply = await authClient.GetFromJsonAsync<BibleChallengeScheduleResponse>(
      "/api/v1/biblia/desafio/cronograma?status=pendentes");
    Assert.NotNull(scheduleAfterApply);
    var pendingIndices = scheduleAfterApply.Days
      .SelectMany(d => d.Chapters)
      .Select(c => c.CanonicalIndex)
      .ToArray();
    Assert.DoesNotContain(500, pendingIndices);
    Assert.True(pendingIndices.SequenceEqual(pendingIndices.OrderBy(i => i)));

    // 3. Prazo vencido sem nova data final -> 400 ProblemDetails com BibleChallenge.DeadlineExpired.
    var expiredDate = new DateOnly(2027, 2, 1);
    var expiredRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequest(NewTargetEndDate: null, ReferenceDate: expiredDate, PreviewOnly: false));
    Assert.Equal(HttpStatusCode.BadRequest, expiredRes.StatusCode);
    Assert.Equal("application/problem+json", expiredRes.Content.Headers.ContentType?.MediaType);
    using (var problem = JsonDocument.Parse(await expiredRes.Content.ReadAsStringAsync()))
    {
      Assert.Equal(BibleErrors.DeadlineExpired.Code, problem.RootElement.GetProperty("code").GetString());
    }

    // 4. Prazo vencido com nova data final anterior à referência -> 400 InvalidTargetEndDate.
    var invalidTargetRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequest(
        NewTargetEndDate: expiredDate.AddDays(-5),
        ReferenceDate: expiredDate,
        PreviewOnly: false));
    Assert.Equal(HttpStatusCode.BadRequest, invalidTargetRes.StatusCode);
    using (var problem = JsonDocument.Parse(await invalidTargetRes.Content.ReadAsStringAsync()))
    {
      Assert.Equal(BibleErrors.InvalidTargetEndDate.Code, problem.RootElement.GetProperty("code").GetString());
    }

    // 5. Prazo vencido com nova data final válida -> 200 OK com TargetEndDateChanged = true.
    var newTargetEnd = new DateOnly(2027, 5, 1);
    var extendedRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/recalcular",
      new RecalculateBibleChallengePaceRequest(
        NewTargetEndDate: newTargetEnd,
        ReferenceDate: expiredDate,
        PreviewOnly: false));
    Assert.Equal(HttpStatusCode.OK, extendedRes.StatusCode);
    var extended = await extendedRes.Content.ReadFromJsonAsync<RecalculatePaceResponse>();
    Assert.NotNull(extended);
    Assert.True(extended.TargetEndDateChanged);
    Assert.Equal(newTargetEnd, extended.EffectiveTargetEndDate);
    Assert.Equal(3, extended.ScheduleVersion);
    Assert.Equal(2, extended.RecalculationCount);
  }

  /// <summary>
  /// Garante conclusão automática do ciclo ao marcar o 1.301º capítulo via HTTP, bloqueio de mutações posteriores
  /// e registro do ciclo concluído no histórico (<c>GET /api/v1/biblia/desafio/ciclos</c>).
  /// </summary>
  [Fact]
  public async Task Completing_1301st_chapter_auto_completes_cycle_and_records_history()
  {
    var token = await RegisterAndGetAccessTokenAsync(_client, "bible-complete-1301");
    using var authClient = CreateAuthenticatedClient(_factory, token);

    var startDate = new DateOnly(2026, 1, 1);
    var startRes = await authClient.PostAsJsonAsync(
      "/api/v1/biblia/desafio/iniciar",
      new StartBibleChallengeRequest(StartDate: startDate, ReferenceDate: startDate));
    Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
    var started = await startRes.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    var cycleId = started!.ActiveCycle!.Id;
    _createdCycleIds.Add(cycleId);

    // Preenche os primeiros 1.300 capítulos diretamente no SQL Server para testar o gatilho exato no 1.301º via HTTP.
    using (var scope = _factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<BibleDbContext>();
      var completedAt = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
      var completions = Enumerable.Range(1, BibleModule.ExpectedChapterCount - 1)
        .Select(idx => new BibleChapterCompletionEntity
        {
          CycleId = cycleId,
          CanonicalChapterIndex = idx,
          CompletedOnDate = new DateOnly(2026, 12, 30),
          CompletedAtUtc = completedAt
        });
      db.ChallengeCompletions.AddRange(completions);
      await db.SaveChangesAsync();
    }

    // Marca o 1.301º capítulo via HTTP.
    var finalRes = await authClient.PutAsJsonAsync(
      $"/api/v1/biblia/desafio/capitulos/{BibleModule.ExpectedChapterCount}",
      new SetChapterCompletionRequest(true, new DateOnly(2026, 12, 31)));
    Assert.Equal(HttpStatusCode.OK, finalRes.StatusCode);
    var finalDto = await finalRes.Content.ReadFromJsonAsync<ChapterCompletionUpdateResponse>();
    Assert.NotNull(finalDto);
    Assert.True(finalDto.CycleJustCompleted);
    Assert.Equal("Completed", finalDto.CycleStatus);
    Assert.Equal(BibleModule.ExpectedChapterCount, finalDto.CompletedChapters);
    Assert.Equal(100.0, finalDto.CompletionPercentage);

    // Sem ciclo ativo após conclusão; histórico contabiliza 1 ciclo concluído.
    var statusAfter = await authClient.GetFromJsonAsync<ActiveBibleChallengeResponse>("/api/v1/biblia/desafio");
    Assert.NotNull(statusAfter);
    Assert.False(statusAfter.HasActiveChallenge);
    Assert.Equal(1, statusAfter.CompletedCyclesCount);
    Assert.Equal(1, statusAfter.PreviousCyclesCount);

    // Tentativa de mutação pós-conclusão retorna 404 (nenhum ciclo ativo).
    var afterMutation = await authClient.PutAsJsonAsync(
      "/api/v1/biblia/desafio/capitulos/1",
      new SetChapterCompletionRequest(false, new DateOnly(2026, 12, 31)));
    Assert.Equal(HttpStatusCode.NotFound, afterMutation.StatusCode);

    // Histórico lista o ciclo como Completed.
    var history = await authClient.GetFromJsonAsync<BibleChallengeCyclesResponse>("/api/v1/biblia/desafio/ciclos");
    Assert.NotNull(history);
    var completed = Assert.Single(history.Cycles);
    Assert.Equal(cycleId, completed.Id);
    Assert.Equal("Completed", completed.Status);
    Assert.Equal(BibleModule.ExpectedChapterCount, completed.CompletedChapters);
    Assert.NotNull(completed.CompletedAtUtc);
  }

  /// <summary>
  /// Garante cabeçalhos de cache privado (24h), <c>ETag</c> baseado em <c>ContentHash</c>,
  /// retorno <c>304 Not Modified</c> em <c>If-None-Match</c> (forte e fraco) e validação de índice em <c>/capitulos/{id}</c>.
  /// </summary>
  [Fact]
  public async Task Chapter_endpoint_returns_cache_headers_etag_and_304_on_if_none_match()
  {
    var token = await RegisterAndGetAccessTokenAsync(_client, "bible-etag");
    using var authClient = CreateAuthenticatedClient(_factory, token);

    var firstRes = await authClient.GetAsync("/api/v1/biblia/capitulos/1");
    Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);
    Assert.NotNull(firstRes.Headers.CacheControl);
    Assert.True(firstRes.Headers.CacheControl!.Private);
    Assert.Equal(TimeSpan.FromSeconds(86400), firstRes.Headers.CacheControl.MaxAge);

    var etag = firstRes.Headers.ETag;
    Assert.NotNull(etag);

    var chapter = await firstRes.Content.ReadFromJsonAsync<BibleChapterTextResponse>();
    Assert.NotNull(chapter);
    Assert.Equal(1, chapter.CanonicalIndex);
    Assert.Equal("Gn", chapter.BookAbbreviation);
    Assert.Equal($"\"{chapter.ContentHash}\"", etag!.Tag);
    Assert.NotEmpty(chapter.Verses);

    // Reenvio com ETag forte -> 304 Not Modified.
    using (var strongReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/biblia/capitulos/1"))
    {
      strongReq.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{chapter.ContentHash}\""));
      using var strongRes = await authClient.SendAsync(strongReq);
      Assert.Equal(HttpStatusCode.NotModified, strongRes.StatusCode);
    }

    // Reenvio com ETag fraco (W/) -> 304 Not Modified.
    using (var weakReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/biblia/capitulos/1"))
    {
      weakReq.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{chapter.ContentHash}\"", isWeak: true));
      using var weakRes = await authClient.SendAsync(weakReq);
      Assert.Equal(HttpStatusCode.NotModified, weakRes.StatusCode);
    }

    // Índices fora da faixa 1..1301 -> 400 BadRequest.
    using var invalidZero = await authClient.GetAsync("/api/v1/biblia/capitulos/0");
    Assert.Equal(HttpStatusCode.BadRequest, invalidZero.StatusCode);

    using var invalidHigh = await authClient.GetAsync("/api/v1/biblia/capitulos/1302");
    Assert.Equal(HttpStatusCode.BadRequest, invalidHigh.StatusCode);
  }

  /// <summary>
  /// Garante que duas requisições simultâneas de início para a mesma conta criam no máximo 1 ciclo ativo
  /// (<c>201 Created</c> + <c>422 UnprocessableEntity</c>).
  /// </summary>
  [Fact]
  public async Task Concurrent_start_requests_allow_only_one_active_cycle()
  {
    var token = await RegisterAndGetAccessTokenAsync(_client, "bible-race");
    using var client1 = CreateAuthenticatedClient(_factory, token);
    using var client2 = CreateAuthenticatedClient(_factory, token);

    var payload = new StartBibleChallengeRequest(StartDate: new DateOnly(2026, 5, 1));
    var responses = await Task.WhenAll(
      client1.PostAsJsonAsync("/api/v1/biblia/desafio/iniciar", payload),
      client2.PostAsJsonAsync("/api/v1/biblia/desafio/iniciar", payload));

    var statuses = responses.Select(r => r.StatusCode).OrderBy(s => (int)s).ToArray();
    Assert.Equal([HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity], statuses);

    var createdResponse = responses.Single(r => r.StatusCode == HttpStatusCode.Created);
    var created = await createdResponse.Content.ReadFromJsonAsync<ActiveBibleChallengeResponse>();
    _createdCycleIds.Add(created!.ActiveCycle!.Id);
  }

  /// <summary>
  /// Garante que a política de rate limiting <c>"autenticado"</c> protege <c>/api/v1/biblia/*</c>
  /// retornando <c>429 Too Many Requests</c> em <c>application/problem+json</c> acima do limite configurado.
  /// </summary>
  [Fact]
  public async Task Authenticated_rate_limit_returns_429_with_problem_details()
  {
    var overrides = new Dictionary<string, string?>
    {
      ["RateLimiting:AuthenticatedPermitLimit"] = "2"
    };

    await using var rateLimitedFactory = new LiturgWebApplicationFactory(_sql, settingsOverrides: overrides);
    using var anonClient = rateLimitedFactory.CreateClient();
    var token = await RegisterAndGetAccessTokenAsync(anonClient, "bible-ratelimit");
    using var authClient = CreateAuthenticatedClient(rateLimitedFactory, token);

    var first = await authClient.GetAsync("/api/v1/biblia/desafio");
    var second = await authClient.GetAsync("/api/v1/biblia/desafio");
    var third = await authClient.GetAsync("/api/v1/biblia/desafio");

    Assert.Equal(HttpStatusCode.OK, first.StatusCode);
    Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    Assert.Equal("application/problem+json", third.Content.Headers.ContentType?.MediaType);

    using var problem = JsonDocument.Parse(await third.Content.ReadAsStringAsync());
    Assert.Equal(429, problem.RootElement.GetProperty("status").GetInt32());
    Assert.Equal("rate_limit.exceeded", problem.RootElement.GetProperty("code").GetString());
    Assert.Equal("RateLimit", problem.RootElement.GetProperty("errorType").GetString());
  }

  /// <summary>
  /// Garante que o documento OpenAPI v1 (consumido pelo Scalar) expõe todos os 10 endpoints do módulo <c>Bible</c>.
  /// </summary>
  [Fact]
  public async Task OpenApi_v1_document_exposes_all_ten_bible_endpoints()
  {
    var response = await _client.GetAsync("/openapi/v1.json");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);

    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var paths = doc.RootElement.GetProperty("paths");

    string[] expectedPaths =
    [
      "/api/v1/biblia/desafio",
      "/api/v1/biblia/desafio/iniciar",
      "/api/v1/biblia/desafio/reiniciar",
      "/api/v1/biblia/desafio/cronograma",
      "/api/v1/biblia/desafio/dias/{dayNumber}",
      "/api/v1/biblia/desafio/capitulos/{canonicalIndex}",
      "/api/v1/biblia/desafio/dias/{dayNumber}/concluir",
      "/api/v1/biblia/desafio/recalcular",
      "/api/v1/biblia/desafio/ciclos",
      "/api/v1/biblia/capitulos/{canonicalIndex}"
    ];

    foreach (var path in expectedPaths)
    {
      Assert.True(paths.TryGetProperty(path, out _), $"Rota ausente no OpenAPI v1: {path}");
    }
  }

  private static void AssertNoStore(HttpResponseMessage response)
  {
    Assert.NotNull(response.Headers.CacheControl);
    Assert.True(response.Headers.CacheControl!.NoStore, "Esperado Cache-Control: no-store na resposta.");
  }

  private static HttpClient CreateAuthenticatedClient(LiturgWebApplicationFactory factory, string accessToken)
  {
    var client = factory.CreateClient();
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    return client;
  }

  private static async Task<string> RegisterAndGetAccessTokenAsync(HttpClient client, string emailPrefix)
  {
    var email = $"{emailPrefix}-{Guid.NewGuid():N}@liturg.test";
    var register = await client.PostAsJsonAsync(
      "/conta/cadastro",
      new { Email = email, Password = "senha-forte-1234", DisplayName = "Leitor Bíblico" });
    register.EnsureSuccessStatusCode();

    var session = await register.Content.ReadFromJsonAsync<AuthSessionResponse>();
    Assert.NotNull(session);
    Assert.False(string.IsNullOrWhiteSpace(session.AccessToken));
    return session.AccessToken;
  }

  private static async Task EnsureRealBibleCorpusSeededAsync(IServiceProvider services)
  {
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<BibleDbContext>();
    await db.Database.MigrateAsync();

    var existingCount = await db.Chapters.CountAsync();
    if (existingCount == BibleModule.ExpectedChapterCount)
    {
      return;
    }

    var bibleJsonPath = LocateRealBibleJsonPath();
    await using var stream = File.OpenRead(bibleJsonPath);
    var parseResult = await BibleCorpusJsonSerializer.DeserializeAsync(stream);
    Assert.True(parseResult.IsSuccess, parseResult.IsFailure ? parseResult.Error.Message : string.Empty);

    var ingestionRepo = new SqlBibleIngestionRepository(db);
    var command = new IngestBibleCorpusCommand(ingestionRepo);
    var ingestResult = await command.ExecuteAsync(new IngestBibleCorpusRequest(parseResult.Value, DryRun: false));
    Assert.True(ingestResult.IsSuccess, ingestResult.IsFailure ? ingestResult.Error.Message : string.Empty);
  }

  private static string LocateRealBibleJsonPath()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      var candidate = Path.Combine(dir.FullName, "docs", "data_fonts", "biblia-catolica.json");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      dir = dir.Parent;
    }

    throw new FileNotFoundException("Arquivo docs/data_fonts/biblia-catolica.json não encontrado a partir do diretório de testes.");
  }

  private sealed record AuthSessionResponse(string AccessToken);
}
