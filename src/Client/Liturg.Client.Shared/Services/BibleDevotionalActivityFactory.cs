using System.Security.Cryptography;
using System.Text;
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Referência leve de capítulo (abreviação CNBB e número) usada para compor o título da atividade no calendário.
/// </summary>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Ex</c>).</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
public sealed record BibleDayChapterLabel(string BookAbbreviation, int ChapterNumber);

/// <summary>
/// Fábrica pura responsável por gerar registros idempotentes de <see cref="LocalDevotionalActivity"/>
/// para dias concluídos do Desafio de Leitura da Bíblia em 1 Ano.
/// </summary>
public static class BibleDevotionalActivityFactory
{
  private const int MaxTitleLength = 200;

  // Namespace UUIDv5 fixo e exclusivo do LITURG para atividades do Desafio da Bíblia.
  private static readonly Guid LiturgBibleChallengeNamespace = new("7c2b9a54-3e41-4a7d-9b36-5f8d2b6c1e90");

  /// <summary>
  /// Gera um identificador <see cref="Guid"/> determinístico (UUIDv5 RFC 4122) a partir do par
  /// (<paramref name="cycleId"/>, <paramref name="dayNumber"/>), garantindo idempotência absoluta
  /// entre múltiplas marcações e múltiplos dispositivos.
  /// </summary>
  /// <param name="cycleId">Identificador único do ciclo do desafio.</param>
  /// <param name="dayNumber">Número sequencial do dia no cronograma (maior ou igual a 1).</param>
  /// <returns><see cref="Guid"/> determinístico versão 5 (variante RFC 4122).</returns>
  public static Guid CreateDeterministicId(Guid cycleId, int dayNumber)
  {
    if (cycleId == Guid.Empty)
    {
      throw new ArgumentException("O identificador do ciclo não pode ser vazio.", nameof(cycleId));
    }

    if (dayNumber < 1)
    {
      throw new ArgumentOutOfRangeException(nameof(dayNumber), "O número do dia deve ser maior ou igual a 1.");
    }

    var namespaceBytes = LiturgBibleChallengeNamespace.ToByteArray();
    SwapByteOrder(namespaceBytes);

    var nameBytes = Encoding.UTF8.GetBytes($"{cycleId:D}:{dayNumber}");
    var buffer = new byte[namespaceBytes.Length + nameBytes.Length];
    Buffer.BlockCopy(namespaceBytes, 0, buffer, 0, namespaceBytes.Length);
    Buffer.BlockCopy(nameBytes, 0, buffer, namespaceBytes.Length, nameBytes.Length);

    var hash = SHA1.HashData(buffer);
    var guidBytes = new byte[16];
    Array.Copy(hash, 0, guidBytes, 0, 16);

    // Define versão 5 (SHA-1) e variante RFC 4122.
    guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
    guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);

    SwapByteOrder(guidBytes);
    return new Guid(guidBytes);
  }

  /// <summary>
  /// Constrói o identificador de referência estável no formato <c>biblia:{CycleId}:dia-{DayNumber}</c>.
  /// </summary>
  /// <param name="cycleId">Identificador único do ciclo.</param>
  /// <param name="dayNumber">Número sequencial do dia no cronograma.</param>
  /// <returns>Cadeia estável de referência.</returns>
  public static string BuildReferenceId(Guid cycleId, int dayNumber) =>
    $"biblia:{cycleId:D}:dia-{dayNumber}";

  /// <summary>
  /// Formata o título legível da atividade no calendário devocional (ex.: <c>Desafio da Bíblia — Dia 12 (Gn 37–40)</c>).
  /// </summary>
  /// <param name="dayNumber">Número sequencial do dia concluído.</param>
  /// <param name="chapters">Capítulos do dia em ordem canônica.</param>
  /// <returns>Título formatado e limitado a 200 caracteres.</returns>
  public static string FormatDayTitle(int dayNumber, IReadOnlyList<BibleDayChapterLabel>? chapters)
  {
    var prefix = $"Desafio da Bíblia — Dia {dayNumber}";
    if (chapters is null || chapters.Count == 0)
    {
      return prefix;
    }

    var first = chapters[0];
    var last = chapters[^1];
    string rangeText;

    if (chapters.Count == 1)
    {
      rangeText = $"{first.BookAbbreviation} {first.ChapterNumber}";
    }
    else if (string.Equals(first.BookAbbreviation, last.BookAbbreviation, StringComparison.OrdinalIgnoreCase))
    {
      rangeText = first.ChapterNumber == last.ChapterNumber
        ? $"{first.BookAbbreviation} {first.ChapterNumber}"
        : $"{first.BookAbbreviation} {first.ChapterNumber}–{last.ChapterNumber}";
    }
    else
    {
      rangeText = $"{first.BookAbbreviation} {first.ChapterNumber}–{last.BookAbbreviation} {last.ChapterNumber}";
    }

    var title = $"{prefix} ({rangeText})";
    return title.Length <= MaxTitleLength
      ? title
      : title[..(MaxTitleLength - 1)] + "…";
  }

  /// <summary>
  /// Cria a entrada <see cref="LocalDevotionalActivity"/> pronta para persistência em <see cref="IDevotionalActivityStore"/>.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo do desafio.</param>
  /// <param name="dayNumber">Número sequencial do dia concluído.</param>
  /// <param name="completedOnDate">Data civil local da conclusão.</param>
  /// <param name="chapters">Capítulos que compõem o dia concluído.</param>
  /// <param name="completedAtUtc">Instante em UTC da conclusão.</param>
  /// <returns>Entrada pronta para gravação e sincronização append-only.</returns>
  public static LocalDevotionalActivity CreateEntry(
    Guid cycleId,
    int dayNumber,
    DateOnly completedOnDate,
    IReadOnlyList<BibleDayChapterLabel>? chapters,
    DateTimeOffset completedAtUtc) =>
    new(
      Id: CreateDeterministicId(cycleId, dayNumber),
      ActivityKind: IDevotionalActivityStore.BibleChallengeKind,
      ReferenceDate: completedOnDate,
      ReferenceId: BuildReferenceId(cycleId, dayNumber),
      Title: FormatDayTitle(dayNumber, chapters),
      CompletedAtUtc: completedAtUtc);

  private static void SwapByteOrder(byte[] guid)
  {
    (guid[0], guid[3]) = (guid[3], guid[0]);
    (guid[1], guid[2]) = (guid[2], guid[1]);
    (guid[4], guid[5]) = (guid[5], guid[4]);
    (guid[6], guid[7]) = (guid[7], guid[6]);
  }
}
