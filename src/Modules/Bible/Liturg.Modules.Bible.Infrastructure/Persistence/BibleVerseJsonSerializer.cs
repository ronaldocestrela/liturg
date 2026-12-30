using System.Text.Encodings.Web;
using System.Text.Json;
using Liturg.Modules.Bible.Domain;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Serializador JSON interno para conversão entre <see cref="BibleVerse"/> e a coluna <c>VersesJson</c>.
/// </summary>
internal static class BibleVerseJsonSerializer
{
  private static readonly JsonSerializerOptions SerializeOptions = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
  };

  private static readonly JsonSerializerOptions DeserializeOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  /// <summary>
  /// Serializa a coleção de versículos em JSON compacto preservando caracteres acentuados em PT-BR.
  /// </summary>
  public static string Serialize(IReadOnlyList<BibleVerse> verses)
  {
    ArgumentNullException.ThrowIfNull(verses);
    return JsonSerializer.Serialize(verses, SerializeOptions);
  }

  /// <summary>
  /// Deserializa o conteúdo da coluna <c>VersesJson</c> para uma lista imutável de <see cref="BibleVerse"/>.
  /// </summary>
  public static IReadOnlyList<BibleVerse> Deserialize(string? versesJson)
  {
    if (string.IsNullOrWhiteSpace(versesJson))
    {
      return [];
    }

    var verses = JsonSerializer.Deserialize<List<BibleVerse>>(versesJson, DeserializeOptions);
    return verses is null ? [] : Array.AsReadOnly(verses.ToArray());
  }
}
