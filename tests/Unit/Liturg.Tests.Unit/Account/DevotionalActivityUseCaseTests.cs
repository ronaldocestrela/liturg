using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Xunit;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Testes unitários das regras e casos de uso do log append-only de atividades devocionais.
/// </summary>
public sealed class DevotionalActivityUseCaseTests
{
  /// <summary>
  /// Aceita entradas válidas de leitura diária e oração feita, ordenando cronologicamente e deduplicando por Id.
  /// </summary>
  [Fact]
  public async Task Append_mescla_entradas_validas_sem_duplicar_por_id()
  {
    var repository = new FakeAccountRepository();
    var user = await repository.CreateUserAsync("devoto@liturg.test", "Devoto", null, CancellationToken.None);
    var append = new AppendDevotionalActivities(repository);
    var get = new GetDevotionalActivities(repository);

    var id1 = Guid.NewGuid();
    var id2 = Guid.NewGuid();
    var entry1 = new DevotionalActivityEntry(
      id1,
      DevotionalActivityRules.LiturgyKind,
      new DateOnly(2026, 12, 7),
      null,
      "Segunda-feira da 2ª Semana do Advento",
      new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    var entry2 = new DevotionalActivityEntry(
      id2,
      DevotionalActivityRules.PrayerKind,
      new DateOnly(2026, 12, 7),
      "pai_nosso",
      "Pai Nosso",
      new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero));

    var firstWrite = await append.ExecuteAsync(user.Id, 0, [entry1, entry2], CancellationToken.None);
    Assert.True(firstWrite.IsSuccess);
    Assert.Equal(1, firstWrite.Value!.Version);
    Assert.Equal(2, firstWrite.Value.Entries.Count);
    Assert.Equal(id2, firstWrite.Value.Entries[0].Id);
    Assert.Equal(id1, firstWrite.Value.Entries[1].Id);

    // Reenviar o mesmo Id não duplica a entrada.
    var secondWrite = await append.ExecuteAsync(user.Id, 1, [entry1], CancellationToken.None);
    Assert.True(secondWrite.IsSuccess);
    Assert.Equal(2, secondWrite.Value!.Version);
    Assert.Equal(2, secondWrite.Value.Entries.Count);

    var loaded = await get.ExecuteAsync(user.Id, CancellationToken.None);
    Assert.Equal(2, loaded.Version);
    Assert.Equal(2, loaded.Entries.Count);
  }

  /// <summary>
  /// Retorna conflito (422) quando a versão informada pelo cliente está atrás do servidor.
  /// </summary>
  [Fact]
  public async Task Append_retorna_conflito_quando_versao_esta_desatualizada()
  {
    var repository = new FakeAccountRepository();
    var user = await repository.CreateUserAsync("conflito@liturg.test", "Conflito", null, CancellationToken.None);
    var append = new AppendDevotionalActivities(repository);

    var entry1 = new DevotionalActivityEntry(
      Guid.NewGuid(),
      DevotionalActivityRules.LiturgyKind,
      new DateOnly(2026, 12, 7),
      null,
      "Liturgia do dia",
      DateTimeOffset.UtcNow);
    await append.ExecuteAsync(user.Id, 0, [entry1], CancellationToken.None);

    var entry2 = new DevotionalActivityEntry(
      Guid.NewGuid(),
      DevotionalActivityRules.PrayerKind,
      new DateOnly(2026, 12, 7),
      "ave_maria",
      "Ave Maria",
      DateTimeOffset.UtcNow);
    var conflict = await append.ExecuteAsync(user.Id, 0, [entry2], CancellationToken.None);

    Assert.True(conflict.IsConflict);
    Assert.Equal(AccountErrors.SyncConflict.Code, conflict.Error.Code);
  }

  /// <summary>
  /// Aceita entradas do Desafio da Bíblia normalizando o tipo e preservando a idempotência por Id.
  /// </summary>
  [Fact]
  public async Task Append_aceita_desafio_biblia_e_normaliza_tipo()
  {
    var repository = new FakeAccountRepository();
    var user = await repository.CreateUserAsync("biblia@liturg.test", "Leitor", null, CancellationToken.None);
    var append = new AppendDevotionalActivities(repository);

    var deterministicId = Guid.NewGuid();
    var entry = new DevotionalActivityEntry(
      deterministicId,
      " desafio_biblia ",
      new DateOnly(2026, 12, 29),
      "biblia:11111111-1111-1111-1111-111111111111:dia-12",
      "Desafio da Bíblia — Dia 12 (Gn 37–40)",
      new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));

    var firstWrite = await append.ExecuteAsync(user.Id, 0, [entry], CancellationToken.None);
    Assert.True(firstWrite.IsSuccess);
    Assert.Single(firstWrite.Value!.Entries);
    Assert.Equal(DevotionalActivityRules.BibleChallengeKind, firstWrite.Value.Entries[0].ActivityKind);
    Assert.Equal("biblia:11111111-1111-1111-1111-111111111111:dia-12", firstWrite.Value.Entries[0].ReferenceId);

    var duplicateWrite = await append.ExecuteAsync(user.Id, 1, [entry], CancellationToken.None);
    Assert.True(duplicateWrite.IsSuccess);
    Assert.Single(duplicateWrite.Value!.Entries);
  }

  /// <summary>
  /// Rejeita entradas com tipo inválido, Id vazio ou título em branco via Result de validação.
  /// </summary>
  [Theory]
  [InlineData("TIPO_DESCONHECIDO", "Título válido")]
  [InlineData("LEITURA_DIARIA", "")]
  [InlineData("ORACAO", "   ")]
  [InlineData("DESAFIO_BIBLIA", "   ")]
  public async Task Append_rejeita_entrada_invalida(string kind, string title)
  {
    var repository = new FakeAccountRepository();
    var user = await repository.CreateUserAsync("invalido@liturg.test", "Inválido", null, CancellationToken.None);
    var append = new AppendDevotionalActivities(repository);

    var invalid = new DevotionalActivityEntry(
      Guid.NewGuid(),
      kind,
      new DateOnly(2026, 12, 7),
      null,
      title,
      DateTimeOffset.UtcNow);

    var result = await append.ExecuteAsync(user.Id, 0, [invalid], CancellationToken.None);
    Assert.False(result.IsSuccess);
    Assert.False(result.IsConflict);
    Assert.Equal(AccountErrors.InvalidActivityEntry.Code, result.Error.Code);
  }
}
