namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Contrato de plataforma para suprimir automaticamente a exibição e o carregamento de anúncios (AdSense / AdMob)
/// quando o usuário autenticado possui assinatura ativa no LITURG (ADR-0040).
/// </summary>
public interface IAdSuppressionService
{
  /// <summary>
  /// Indica se os anúncios estão atualmente suprimidos na sessão local do cliente.
  /// </summary>
  bool IsAdsSuppressed { get; }

  /// <summary>
  /// Atualiza o estado de supressão de anúncios na plataforma atual.
  /// </summary>
  /// <param name="suppressed"><c>true</c> para ocultar/impedir anúncios (assinante ativo); <c>false</c> para comportamento padrão.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task SetAdsSuppressedAsync(bool suppressed, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementação padrão sem operação de <see cref="IAdSuppressionService"/> para hosts sem SDK de anúncios ativo (SSR, Mobile atual e testes).
/// </summary>
public sealed class NullAdSuppressionService : IAdSuppressionService
{
  /// <inheritdoc />
  public bool IsAdsSuppressed { get; private set; }

  /// <inheritdoc />
  public Task SetAdsSuppressedAsync(bool suppressed, CancellationToken cancellationToken = default)
  {
    IsAdsSuppressed = suppressed;
    return Task.CompletedTask;
  }
}
