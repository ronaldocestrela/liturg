namespace Liturg.Client.Shared.Services;

/// <summary>
/// Controla o aviso breve exibido quando o compartilhamento copia texto para a área de transferência.
/// </summary>
public sealed class ShareFeedbackService : IDisposable
{
  private readonly TimeSpan _duration;
  private CancellationTokenSource? _dismissCts;

  /// <summary>
  /// Inicializa o serviço com duração padrão de exibição do aviso.
  /// </summary>
  public ShareFeedbackService()
    : this(TimeSpan.FromMilliseconds(2800))
  {
  }

  /// <summary>
  /// Inicializa o serviço com duração customizada (útil para testes).
  /// </summary>
  public ShareFeedbackService(TimeSpan duration)
  {
    _duration = duration;
  }

  /// <summary>
  /// Mensagem atualmente visível ou nula quando oculta.
  /// </summary>
  public string? Message { get; private set; }

  /// <summary>
  /// Notifica mudança de visibilidade ou texto do aviso.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Exibe uma mensagem breve e agenda ocultação automática.
  /// </summary>
  public void Show(string message)
  {
    if (string.IsNullOrWhiteSpace(message))
    {
      return;
    }

    CancelPendingDismiss();
    Message = message.Trim();
    Changed?.Invoke();

    if (_duration <= TimeSpan.Zero)
    {
      return;
    }

    var cts = new CancellationTokenSource();
    _dismissCts = cts;
    _ = AutoDismissAsync(cts);
  }

  /// <summary>
  /// Oculta imediatamente o aviso atual.
  /// </summary>
  public void Dismiss()
  {
    CancelPendingDismiss();
    if (Message is null)
    {
      return;
    }

    Message = null;
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose()
  {
    CancelPendingDismiss();
  }

  private async Task AutoDismissAsync(CancellationTokenSource cts)
  {
    try
    {
      await Task.Delay(_duration, cts.Token);
      if (cts.IsCancellationRequested)
      {
        return;
      }

      Message = null;
      Changed?.Invoke();
    }
    catch (OperationCanceledException)
    {
      // Substituído por novo aviso ou encerrado.
    }
  }

  private void CancelPendingDismiss()
  {
    if (_dismissCts is null)
    {
      return;
    }

    _dismissCts.Cancel();
    _dismissCts.Dispose();
    _dismissCts = null;
  }
}
