namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Porta de acesso ao catálogo embutido de liturgia por data.
/// </summary>
public interface ILiturgyRepository
{
  /// <summary>
  /// Monta a liturgia do catálogo offline para a data informada.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  DailyLiturgy GetByDate(DateOnly date);
}