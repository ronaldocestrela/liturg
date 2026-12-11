using System.Globalization;
using System.Text;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Metadados canônicos de um livro da Bíblia Católica Apostólica Romana.
/// </summary>
/// <param name="Order">Ordem canônica do livro (1 a 73).</param>
/// <param name="Testament">Testamento ao qual o livro pertence.</param>
/// <param name="CanonicalName">Nome oficial em Português do Brasil (padrão CNBB).</param>
/// <param name="Abbreviation">Abreviação canônica CNBB (ex.: <c>Jo</c>, <c>2Mc</c>, <c>Eclo</c>).</param>
/// <param name="IsDeuterocanonical">Indica se o livro faz parte do conjunto deuterocanônico do Antigo Testamento.</param>
/// <param name="Aliases">Formas alternativas aceitas para resolução e parsing de referências.</param>
public sealed record CatholicBibleBook(
  int Order,
  Testament Testament,
  string CanonicalName,
  string Abbreviation,
  bool IsDeuterocanonical,
  IReadOnlyList<string> Aliases);

/// <summary>
/// Catálogo oficial imutável dos 73 livros da Bíblia Católica Apostólica Romana (46 AT + 27 NT).
/// </summary>
public static class CatholicBibleCanon
{
  private static readonly IReadOnlyList<CatholicBibleBook> AllBooks =
  [
    // Antigo Testamento (46 livros, incluindo os 7 deuterocanônicos)
    Book(1, Testament.OldTestament, "Gênesis", "Gn", false, "gen"),
    Book(2, Testament.OldTestament, "Êxodo", "Ex", false, "exo"),
    Book(3, Testament.OldTestament, "Levítico", "Lv", false, "lev"),
    Book(4, Testament.OldTestament, "Números", "Nm", false, "num"),
    Book(5, Testament.OldTestament, "Deuteronômio", "Dt", false, "deut"),
    Book(6, Testament.OldTestament, "Josué", "Js", false, "jos"),
    Book(7, Testament.OldTestament, "Juízes", "Jz", false, "jui"),
    Book(8, Testament.OldTestament, "Rute", "Rt", false, "rut"),
    Book(9, Testament.OldTestament, "1 Samuel", "1Sm", false, "1 sm", "1sam", "1 sam"),
    Book(10, Testament.OldTestament, "2 Samuel", "2Sm", false, "2 sm", "2sam", "2 sam"),
    Book(11, Testament.OldTestament, "1 Reis", "1Rs", false, "1 rs", "1reis"),
    Book(12, Testament.OldTestament, "2 Reis", "2Rs", false, "2 rs", "2reis"),
    Book(13, Testament.OldTestament, "1 Crônicas", "1Cr", false, "1 cr", "1cronicas"),
    Book(14, Testament.OldTestament, "2 Crônicas", "2Cr", false, "2 cr", "2cronicas"),
    Book(15, Testament.OldTestament, "Esdras", "Esd", false, "esdr"),
    Book(16, Testament.OldTestament, "Neemias", "Ne", false, "nee"),
    Book(17, Testament.OldTestament, "Tobias", "Tb", true, "tob"),
    Book(18, Testament.OldTestament, "Judite", "Jt", true, "jdt"),
    Book(19, Testament.OldTestament, "Ester", "Est", false, "et"),
    Book(20, Testament.OldTestament, "1 Macabeus", "1Mc", true, "1 mc", "1mac", "1 mac"),
    Book(21, Testament.OldTestament, "2 Macabeus", "2Mc", true, "2 mc", "2mac", "2 mac"),
    Book(22, Testament.OldTestament, "Jó", "Jó", false, "job"),
    Book(23, Testament.OldTestament, "Salmos", "Sl", false, "salmo", "slm", "ps"),
    Book(24, Testament.OldTestament, "Provérbios", "Pr", false, "prov"),
    Book(25, Testament.OldTestament, "Eclesiastes", "Ecl", false, "coele", "qoh", "qohelet"),
    Book(26, Testament.OldTestament, "Cântico dos Cânticos", "Ct", false, "cantico", "cantares", "cnt"),
    Book(27, Testament.OldTestament, "Sabedoria", "Sb", true, "sab"),
    Book(28, Testament.OldTestament, "Eclesiástico", "Eclo", true, "siracida", "sir", "eclesiastico"),
    Book(29, Testament.OldTestament, "Isaías", "Is", false, "isa"),
    Book(30, Testament.OldTestament, "Jeremias", "Jr", false, "jer"),
    Book(31, Testament.OldTestament, "Lamentações", "Lm", false, "lam"),
    Book(32, Testament.OldTestament, "Baruc", "Br", true, "bar", "baruque"),
    Book(33, Testament.OldTestament, "Ezequiel", "Ez", false, "ezeq"),
    Book(34, Testament.OldTestament, "Daniel", "Dn", false, "dan"),
    Book(35, Testament.OldTestament, "Oseias", "Os", false, "ose"),
    Book(36, Testament.OldTestament, "Joel", "Jl", false, "joe"),
    Book(37, Testament.OldTestament, "Amós", "Am", false, "amo"),
    Book(38, Testament.OldTestament, "Abdias", "Ab", false, "obadias", "ob"),
    Book(39, Testament.OldTestament, "Jonas", "Jn", false, "jon"),
    Book(40, Testament.OldTestament, "Miqueias", "Mq", false, "miq"),
    Book(41, Testament.OldTestament, "Naum", "Na", false, "nau"),
    Book(42, Testament.OldTestament, "Habacuc", "Hab", false, "habacuque"),
    Book(43, Testament.OldTestament, "Sofonias", "Sf", false, "sof"),
    Book(44, Testament.OldTestament, "Ageu", "Ag", false, "age"),
    Book(45, Testament.OldTestament, "Zacarias", "Zc", false, "zac"),
    Book(46, Testament.OldTestament, "Malaquias", "Ml", false, "mal"),

    // Novo Testamento (27 livros)
    Book(47, Testament.NewTestament, "Mateus", "Mt", false, "mat"),
    Book(48, Testament.NewTestament, "Marcos", "Mc", false, "mar", "mr"),
    Book(49, Testament.NewTestament, "Lucas", "Lc", false, "luc"),
    Book(50, Testament.NewTestament, "João", "Jo", false, "joao"),
    Book(51, Testament.NewTestament, "Atos dos Apóstolos", "At", false, "atos"),
    Book(52, Testament.NewTestament, "Romanos", "Rm", false, "rom"),
    Book(53, Testament.NewTestament, "1 Coríntios", "1Cor", false, "1 cor", "1corintios", "1co", "1 co"),
    Book(54, Testament.NewTestament, "2 Coríntios", "2Cor", false, "2 cor", "2corintios", "2co", "2 co"),
    Book(55, Testament.NewTestament, "Gálatas", "Gl", false, "gal"),
    Book(56, Testament.NewTestament, "Efésios", "Ef", false, "efe"),
    Book(57, Testament.NewTestament, "Filipenses", "Fl", false, "fil", "fp"),
    Book(58, Testament.NewTestament, "Colossenses", "Cl", false, "col"),
    Book(59, Testament.NewTestament, "1 Tessalonicenses", "1Ts", false, "1 ts", "1tess", "1 tess"),
    Book(60, Testament.NewTestament, "2 Tessalonicenses", "2Ts", false, "2 ts", "2tess", "2 tess"),
    Book(61, Testament.NewTestament, "1 Timóteo", "1Tm", false, "1 tm", "1tim", "1 tim"),
    Book(62, Testament.NewTestament, "2 Timóteo", "2Tm", false, "2 tm", "2tim", "2 tim"),
    Book(63, Testament.NewTestament, "Tito", "Tt", false, "tit"),
    Book(64, Testament.NewTestament, "Filemon", "Fm", false, "flm", "filemom"),
    Book(65, Testament.NewTestament, "Hebreus", "Hb", false, "heb"),
    Book(66, Testament.NewTestament, "Tiago", "Tg", false, "tia"),
    Book(67, Testament.NewTestament, "1 Pedro", "1Pd", false, "1 pd", "1pe", "1 pe", "1ped", "1 ped"),
    Book(68, Testament.NewTestament, "2 Pedro", "2Pd", false, "2 pd", "2pe", "2 pe", "2ped", "2 ped"),
    Book(69, Testament.NewTestament, "1 João", "1Jo", false, "1 jo", "1joao"),
    Book(70, Testament.NewTestament, "2 João", "2Jo", false, "2 jo", "2joao"),
    Book(71, Testament.NewTestament, "3 João", "3Jo", false, "3 jo", "3joao"),
    Book(72, Testament.NewTestament, "Judas", "Jd", false, "jud"),
    Book(73, Testament.NewTestament, "Apocalipse", "Ap", false, "apoc")
  ];

  private static readonly Dictionary<string, CatholicBibleBook> LookupByNormalizedToken = BuildLookup();

  /// <summary>
  /// Lista completa e ordenada dos 73 livros canônicos da Bíblia Católica.
  /// </summary>
  public static IReadOnlyList<CatholicBibleBook> Books => AllBooks;

  /// <summary>
  /// Tokens normalizados (nomes, abreviações e aliases) ordenados do mais longo para o mais curto para parsing.
  /// </summary>
  internal static IReadOnlyList<string> OrderedNormalizedTokens { get; } =
    LookupByNormalizedToken.Keys
      .OrderByDescending(k => k.Length)
      .ThenBy(k => k, StringComparer.Ordinal)
      .ToArray();

  /// <summary>
  /// Resolve um livro canônico a partir de sua abreviação, nome em português ou alias.
  /// </summary>
  /// <param name="nameOrAbbreviation">Abreviação ou nome do livro (ex.: <c>Jo</c>, <c>João</c>, <c>2 Macabeus</c>).</param>
  /// <param name="book">Livro canônico resolvido quando encontrado.</param>
  /// <returns><c>true</c> se o livro pertencer ao cânon católico de 73 livros; caso contrário, <c>false</c>.</returns>
  public static bool TryResolve(string? nameOrAbbreviation, out CatholicBibleBook? book)
  {
    book = null;
    if (string.IsNullOrWhiteSpace(nameOrAbbreviation))
    {
      return false;
    }

    // Distingue explicitamente o livro de "Jó" (com acento) da abreviação "Jo" (Evangelho de João).
    if (string.Equals(nameOrAbbreviation.Trim(), "Jó", StringComparison.OrdinalIgnoreCase))
    {
      book = AllBooks[21];
      return true;
    }

    var normalized = NormalizeToken(nameOrAbbreviation);
    return LookupByNormalizedToken.TryGetValue(normalized, out book);
  }

  /// <summary>
  /// Normaliza um texto removendo diacríticos, pontuação auxiliar e espaços duplicados em minúsculas.
  /// </summary>
  /// <param name="value">Texto de entrada.</param>
  /// <returns>Texto normalizado em minúsculas sem acentos.</returns>
  internal static string NormalizeToken(string value)
  {
    var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
    var sb = new StringBuilder(decomposed.Length);
    var previousWasSpace = false;

    foreach (var ch in decomposed)
    {
      var category = CharUnicodeInfo.GetUnicodeCategory(ch);
      if (category == UnicodeCategory.NonSpacingMark)
      {
        continue;
      }

      if (char.IsLetterOrDigit(ch))
      {
        sb.Append(char.ToLowerInvariant(ch));
        previousWasSpace = false;
      }
      else if (char.IsWhiteSpace(ch) && !previousWasSpace && sb.Length > 0)
      {
        sb.Append(' ');
        previousWasSpace = true;
      }
    }

    return sb.ToString().Trim();
  }

  private static CatholicBibleBook Book(
    int order,
    Testament testament,
    string name,
    string abbreviation,
    bool isDeuterocanonical,
    params string[] aliases) =>
    new(order, testament, name, abbreviation, isDeuterocanonical, aliases);

  private static Dictionary<string, CatholicBibleBook> BuildLookup()
  {
    var map = new Dictionary<string, CatholicBibleBook>(StringComparer.Ordinal);
    foreach (var book in AllBooks)
    {
      // Nota: "Jó" (livro 22) e "Jo" (Evangelho de João, livro 50) colidem sem acento.
      // Mantemos "jo" apontando para João (mais frequente) e "job" / "jo (at)" resolvendo Jó;
      // além disso, a chave exata com acento "jó" é tratada com prioridade antes da remoção de acentos.
      var tokens = new List<string> { book.CanonicalName, book.Abbreviation };
      tokens.AddRange(book.Aliases);

      foreach (var token in tokens)
      {
        var normalized = NormalizeToken(token);
        if (string.IsNullOrEmpty(normalized))
        {
          continue;
        }

        // Em caso de colisão "jó" vs "jo", priorizar João para o token sem acento "jo".
        if (normalized == "jo" && book.Order == 22)
        {
          continue;
        }

        map[normalized] = book;
      }
    }

    return map;
  }
}
