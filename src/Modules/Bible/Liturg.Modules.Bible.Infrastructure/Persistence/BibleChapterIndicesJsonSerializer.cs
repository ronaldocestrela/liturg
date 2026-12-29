using System.Text.Json;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Serializador JSON interno para conversão entre listas de índices canônicos de capítulos e a coluna <c>ChapterIndicesJson</c>.
/// </summary>
internal static class BibleChapterIndicesJsonSerializer
{
  /// <summary>
  /// Serializa uma sequência de índices canônicos em JSON compacto (ex.: <c>[1,2,3]</c>).
  /// </summary>
  public static string Serialize(IReadOnlyList<int> chapterIndices)
  {
    ArgumentNullException.ThrowIfNull(chapterIndices);
    return JsonSerializer.Serialize(chapterIndices);
  }

  /// <summary>
  /// Desserializa o conteúdo da coluna <c>ChapterIndicesJson</c> em uma lista imutável de índices canônicos.
  /// </summary>
  public static IReadOnlyList<int> Deserialize(string? json)
  {
    if (string.IsNullOrWhiteSpace(json))
    {
      return [];
    }

    var values = JsonSerializer.Deserialize<int[]>(json);
    return values is null ? [] : Array.AsReadOnly(values);
  }
}
