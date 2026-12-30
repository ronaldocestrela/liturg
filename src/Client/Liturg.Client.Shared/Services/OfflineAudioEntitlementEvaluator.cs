using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Resultado da avaliação de elegibilidade para reprodução offline de áudios baixados (ADR-0057).
/// </summary>
public enum OfflineAudioEntitlementStatus
{
  /// <summary>Assinatura ativa dentro da janela de tolerância offline de 7 dias.</summary>
  Allowed,
  /// <summary>Não existe registro prévio de assinatura verificada neste dispositivo.</summary>
  MissingSnapshot,
  /// <summary>A última verificação online indicou assinatura inativa ou revogada.</summary>
  RevokedInactive,
  /// <summary>Passaram mais de 7 dias desde a última revalidação online da assinatura.</summary>
  ExpiredGraceWindow,
  /// <summary>O período pago da assinatura expirou além da tolerância offline de 7 dias.</summary>
  ExpiredSubscription
}

/// <summary>
/// Resultado detalhado da avaliação da janela de tolerância offline de 7 dias.
/// </summary>
/// <param name="Status">Classificação da elegibilidade.</param>
/// <param name="ShouldPurgeCache">Indica se os arquivos de <c>audio_cache/</c> devem ser removidos automaticamente por segurança.</param>
/// <param name="ReasonMessage">Mensagem amigável orientada ao usuário quando o acesso offline estiver bloqueado.</param>
public sealed record OfflineAudioEntitlementEvaluation(
  OfflineAudioEntitlementStatus Status,
  bool ShouldPurgeCache,
  string? ReasonMessage)
{
  /// <summary>
  /// Indica se a reprodução offline está permitida.
  /// </summary>
  public bool IsAllowed => Status == OfflineAudioEntitlementStatus.Allowed;
}

/// <summary>
/// Avaliador puro da política de tolerância offline de 7 dias para áudios baixados no Mobile (ADR-0057).
/// </summary>
public static class OfflineAudioEntitlementEvaluator
{
  /// <summary>
  /// Janela máxima permitida para reprodução offline sem revalidação online da assinatura (7 dias).
  /// </summary>
  public static readonly TimeSpan OfflineGraceWindow = TimeSpan.FromDays(7);

  /// <summary>
  /// Avalia se o usuário pode reproduzir áudios offline com base no último snapshot de assinatura verificado.
  /// </summary>
  /// <param name="snapshot">Último snapshot salvo em armazenamento seguro (Keystore/Keychain).</param>
  /// <param name="utcNow">Data e hora UTC atual para avaliação.</param>
  /// <returns>Resultado estruturado indicando permissão ou motivo de bloqueio e necessidade de limpeza.</returns>
  public static OfflineAudioEntitlementEvaluation Evaluate(
    OfflineSubscriptionSnapshot? snapshot,
    DateTimeOffset utcNow)
  {
    if (snapshot is null)
    {
      return new OfflineAudioEntitlementEvaluation(
        OfflineAudioEntitlementStatus.MissingSnapshot,
        ShouldPurgeCache: true,
        ReasonMessage: "Conecte-se à internet para validar sua assinatura antes de ouvir áudios offline.");
    }

    if (!snapshot.HasActiveSubscription)
    {
      return new OfflineAudioEntitlementEvaluation(
        OfflineAudioEntitlementStatus.RevokedInactive,
        ShouldPurgeCache: true,
        ReasonMessage: "Sua assinatura não está ativa. Os áudios offline foram removidos deste dispositivo.");
    }

    // Regra ADR-0057: exige revalidação online ao menos a cada 7 dias (protege contra uso indefinido em modo avião).
    var elapsedSinceVerification = utcNow - snapshot.LastVerifiedAtUtc;
    if (elapsedSinceVerification > OfflineGraceWindow)
    {
      return new OfflineAudioEntitlementEvaluation(
        OfflineAudioEntitlementStatus.ExpiredGraceWindow,
        ShouldPurgeCache: true,
        ReasonMessage: "O prazo de 7 dias sem conexão expirou. Conecte-se à internet para revalidar sua assinatura; os áudios offline foram removidos.");
    }

    if (snapshot.SubscriptionExpiresAtUtc is { } expiresAtUtc
        && utcNow > expiresAtUtc.Add(OfflineGraceWindow))
    {
      return new OfflineAudioEntitlementEvaluation(
        OfflineAudioEntitlementStatus.ExpiredSubscription,
        ShouldPurgeCache: true,
        ReasonMessage: "O período da sua assinatura expirou. Renove sua assinatura online para baixar e ouvir áudios offline.");
    }

    return new OfflineAudioEntitlementEvaluation(
      OfflineAudioEntitlementStatus.Allowed,
      ShouldPurgeCache: false,
      ReasonMessage: null);
  }
}
