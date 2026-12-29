using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para a fábrica determinística de atividades devocionais do Desafio da Bíblia.
/// </summary>
public sealed class BibleDevotionalActivityFactoryTests
{
  /// <summary>
  /// O mesmo par (CycleId, DayNumber) produz sempre exatamente o mesmo UUIDv5 determinístico.
  /// </summary>
  [Fact]
  public void CreateDeterministicId_gera_guid_estavel_e_unico_por_ciclo_e_dia()
  {
    var cycleA = new Guid("11111111-2222-3333-4444-555555555555");
    var cycleB = new Guid("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    var id1 = BibleDevotionalActivityFactory.CreateDeterministicId(cycleA, 12);
    var id2 = BibleDevotionalActivityFactory.CreateDeterministicId(cycleA, 12);
    var idOtherDay = BibleDevotionalActivityFactory.CreateDeterministicId(cycleA, 13);
    var idOtherCycle = BibleDevotionalActivityFactory.CreateDeterministicId(cycleB, 12);

    Assert.NotEqual(Guid.Empty, id1);
    Assert.Equal(id1, id2);
    Assert.NotEqual(id1, idOtherDay);
    Assert.NotEqual(id1, idOtherCycle);
  }

  /// <summary>
  /// Formata corretamente títulos para capítulo único, faixa no mesmo livro, transição entre livros e lista vazia.
  /// </summary>
  [Fact]
  public void FormatDayTitle_formata_faixas_de_capitulos_corretamente()
  {
    var singleChapter = BibleDevotionalActivityFactory.FormatDayTitle(
      1,
      [new BibleDayChapterLabel("Gn", 1)]);
    var sameBookRange = BibleDevotionalActivityFactory.FormatDayTitle(
      12,
      [
        new BibleDayChapterLabel("Gn", 37),
        new BibleDayChapterLabel("Gn", 38),
        new BibleDayChapterLabel("Gn", 39),
        new BibleDayChapterLabel("Gn", 40)
      ]);
    var crossBookRange = BibleDevotionalActivityFactory.FormatDayTitle(
      15,
      [
        new BibleDayChapterLabel("Gn", 50),
        new BibleDayChapterLabel("Ex", 1),
        new BibleDayChapterLabel("Ex", 2)
      ]);
    var emptyChapters = BibleDevotionalActivityFactory.FormatDayTitle(7, []);

    Assert.Equal("Desafio da Bíblia — Dia 1 (Gn 1)", singleChapter);
    Assert.Equal("Desafio da Bíblia — Dia 12 (Gn 37–40)", sameBookRange);
    Assert.Equal("Desafio da Bíblia — Dia 15 (Gn 50–Ex 2)", crossBookRange);
    Assert.Equal("Desafio da Bíblia — Dia 7", emptyChapters);
  }

  /// <summary>
  /// CreateEntry monta a atividade pronta para o log devocional com tipo DESAFIO_BIBLIA e ReferenceId padronizado.
  /// </summary>
  [Fact]
  public void CreateEntry_popula_todos_os_campos_com_id_deterministico_e_reference_id()
  {
    var cycleId = new Guid("11111111-2222-3333-4444-555555555555");
    var completedOn = new DateOnly(2026, 12, 29);
    var completedAtUtc = new DateTimeOffset(2026, 12, 29, 14, 30, 0, TimeSpan.Zero);

    var entry = BibleDevotionalActivityFactory.CreateEntry(
      cycleId,
      12,
      completedOn,
      [new BibleDayChapterLabel("Gn", 37), new BibleDayChapterLabel("Gn", 40)],
      completedAtUtc);

    Assert.Equal(BibleDevotionalActivityFactory.CreateDeterministicId(cycleId, 12), entry.Id);
    Assert.Equal(IDevotionalActivityStore.BibleChallengeKind, entry.ActivityKind);
    Assert.Equal(completedOn, entry.ReferenceDate);
    Assert.Equal($"biblia:{cycleId:D}:dia-12", entry.ReferenceId);
    Assert.Equal("Desafio da Bíblia — Dia 12 (Gn 37–40)", entry.Title);
    Assert.Equal(completedAtUtc, entry.CompletedAtUtc);
  }
}
