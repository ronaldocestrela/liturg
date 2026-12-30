using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Ação devocional iniciada por um usuário não autenticado para conclusão automática após login ou cadastro.
/// </summary>
/// <param name="Kind">Tipo da ação pendente.</param>
/// <param name="ReturnPath">Caminho relativo seguro para onde o usuário deve retornar após autenticar.</param>
/// <param name="CreatedAtUtc">Instante UTC em que a ação pendente foi criada.</param>
/// <param name="DateIso">Data litúrgica ou da oração no formato <c>yyyy-MM-dd</c>, quando aplicável.</param>
/// <param name="PrayerId">Identificador da oração, quando aplicável.</param>
/// <param name="Title">Título amigável da liturgia, oração ou terço.</param>
/// <param name="RosaryKindToken">Token do tipo de terço (<c>SANTO_TERCO</c>, <c>DIVINA_MISERICORDIA</c>, <c>SAO_JOSE</c>).</param>
/// <param name="MysterySetToken">Token do conjunto de mistérios do terço.</param>
public sealed record PendingAccountAction(
  AccountRequiredActionKind Kind,
  string ReturnPath,
  DateTimeOffset CreatedAtUtc,
  string? DateIso = null,
  string? PrayerId = null,
  string? Title = null,
  string? RosaryKindToken = null,
  string? MysterySetToken = null)
{
  /// <summary>
  /// Janela máxima de validade de uma ação pendente (inclusive para retornos de login social).
  /// </summary>
  public static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(15);

  /// <summary>
  /// Cria uma ação pendente para marcação da leitura da Liturgia do Dia.
  /// </summary>
  public static PendingAccountAction ForLiturgyCompletion(
    DateOnly date,
    string title,
    string returnPath,
    DateTimeOffset createdAtUtc) =>
    new(
      AccountRequiredActionKind.LiturgyCompletion,
      SanitizeReturnPath(returnPath, "/liturgia"),
      createdAtUtc,
      DateIso: date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
      Title: title);

  /// <summary>
  /// Cria uma ação pendente para marcação de oração como rezada.
  /// </summary>
  public static PendingAccountAction ForPrayerCompletion(
    string prayerId,
    string title,
    DateOnly date,
    string returnPath,
    DateTimeOffset createdAtUtc) =>
    new(
      AccountRequiredActionKind.PrayerCompletion,
      SanitizeReturnPath(returnPath, $"/oracoes/{Uri.EscapeDataString(prayerId)}"),
      createdAtUtc,
      DateIso: date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
      PrayerId: prayerId,
      Title: title);

  /// <summary>
  /// Cria uma ação pendente para adicionar uma oração aos favoritos.
  /// </summary>
  public static PendingAccountAction ForPrayerFavorite(
    string prayerId,
    string title,
    string returnPath,
    DateTimeOffset createdAtUtc) =>
    new(
      AccountRequiredActionKind.PrayerFavorite,
      SanitizeReturnPath(returnPath, $"/oracoes/{Uri.EscapeDataString(prayerId)}"),
      createdAtUtc,
      PrayerId: prayerId,
      Title: title);

  /// <summary>
  /// Cria uma ação pendente para registrar a conclusão de um terço.
  /// </summary>
  public static PendingAccountAction ForRosaryCompletion(
    string rosaryKindToken,
    string mysterySetToken,
    string title,
    string returnPath,
    DateTimeOffset createdAtUtc) =>
    new(
      AccountRequiredActionKind.RosaryCompletion,
      SanitizeReturnPath(returnPath, "/tercos"),
      createdAtUtc,
      Title: title,
      RosaryKindToken: rosaryKindToken,
      MysterySetToken: mysterySetToken);

  /// <summary>
  /// Verifica se a ação pendente expirou em relação ao instante UTC informado.
  /// </summary>
  public bool IsExpired(DateTimeOffset nowUtc) =>
    nowUtc - CreatedAtUtc > DefaultExpiration;

  /// <summary>
  /// Mensagem discreta exibida na tela <c>/conta</c> informando que a ação será concluída após entrar.
  /// </summary>
  public string BuildAccountNotice() => Kind switch
  {
    AccountRequiredActionKind.LiturgyCompletion =>
      "Entre ou crie sua conta gratuita para concluir automaticamente a marcação da Liturgia do Dia.",
    AccountRequiredActionKind.PrayerCompletion =>
      "Entre ou crie sua conta gratuita para registrar automaticamente esta oração como rezada.",
    AccountRequiredActionKind.PrayerFavorite =>
      "Entre ou crie sua conta gratuita para adicionar automaticamente esta oração aos seus favoritos.",
    AccountRequiredActionKind.RosaryCompletion =>
      "Entre ou crie sua conta gratuita para registrar automaticamente a conclusão deste terço.",
    _ =>
      "Entre ou crie sua conta gratuita para concluir automaticamente sua ação."
  };

  /// <summary>
  /// Mensagem de confirmação breve exibida no toast ao concluir automaticamente a ação após login.
  /// </summary>
  public string BuildConfirmationToast() => Kind switch
  {
    AccountRequiredActionKind.LiturgyCompletion => "Leitura da liturgia marcada como concluída.",
    AccountRequiredActionKind.PrayerCompletion => "Oração marcada como rezada.",
    AccountRequiredActionKind.PrayerFavorite => "Oração adicionada aos favoritos.",
    AccountRequiredActionKind.RosaryCompletion => "Terço registrado no seu histórico.",
    _ => "Ação concluída na sua conta."
  };

  /// <summary>
  /// Garante que o caminho de retorno é um caminho relativo seguro dentro do próprio aplicativo.
  /// </summary>
  public static string SanitizeReturnPath(string? candidate, string fallback = "/")
  {
    if (string.IsNullOrWhiteSpace(candidate))
    {
      return fallback;
    }

    var trimmed = candidate.Trim();
    if (!trimmed.StartsWith('/') || trimmed.StartsWith("//", StringComparison.Ordinal))
    {
      return fallback;
    }

    return trimmed;
  }
}
