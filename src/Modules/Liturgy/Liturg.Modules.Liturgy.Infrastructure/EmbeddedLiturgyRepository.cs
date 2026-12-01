using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Repositório que lê o catálogo embutido do domínio.
/// </summary>
public sealed class EmbeddedLiturgyRepository : ILiturgyRepository
{
  /// <inheritdoc />
  public DailyLiturgy GetByDate(DateOnly date) => FallbackLiturgyCatalog.For(date);
}