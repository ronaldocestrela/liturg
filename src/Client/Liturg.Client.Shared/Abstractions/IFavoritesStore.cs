namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Favoritos locais com versão para sincronização.
/// </summary>
public interface IFavoritesStore
{
  /// <summary>
  /// Versão conhecida do documento.
  /// </summary>
  long Version { get; }

  /// <summary>
  /// Carrega favoritos.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Indica se a oração é favorita.
  /// </summary>
  bool IsFavorite(string prayerId);

  /// <summary>
  /// Alterna favorito e incrementa necessidade de envio.
  /// </summary>
  Task ToggleAsync(string prayerId);

  /// <summary>
  /// Lista atual.
  /// </summary>
  IReadOnlyList<string> PrayerIds { get; }

  /// <summary>
  /// Data civil em que o marco de 3 orações favoritas foi atingido pela primeira vez, quando aplicável.
  /// </summary>
  DateOnly? MilestoneReachedDate => null;

  /// <summary>
  /// Aplica cópia vinda da conta.
  /// </summary>
  Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds);

  /// <summary>
  /// Atualiza versão após PUT bem-sucedido.
  /// </summary>
  Task SetVersionAsync(long version);
}