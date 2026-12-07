namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Registro local de uma atividade devocional concluída (leitura diária realizada ou oração feita)
/// para histórico offline e sincronização append-only.
/// </summary>
/// <param name="Id">Identificador único gerado no cliente.</param>
/// <param name="ActivityKind">Tipo da atividade (<c>LEITURA_DIARIA</c> ou <c>ORACAO</c>).</param>
/// <param name="ReferenceDate">Data civil de referência da atividade.</param>
/// <param name="ReferenceId">Identificador opcional do recurso associado (ex.: id da oração).</param>
/// <param name="Title">Título legível da atividade no momento do registro.</param>
/// <param name="CompletedAtUtc">Instante em UTC no qual a atividade foi concluída.</param>
public sealed record LocalDevotionalActivity(
  Guid Id,
  string ActivityKind,
  DateOnly ReferenceDate,
  string? ReferenceId,
  string Title,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Persistência local do histórico append-only de atividades devocionais com versão para sincronização.
/// </summary>
public interface IDevotionalActivityStore
{
  /// <summary>
  /// Token estável para leitura diária concluída.
  /// </summary>
  const string LiturgyKind = "LEITURA_DIARIA";

  /// <summary>
  /// Token estável para oração realizada.
  /// </summary>
  const string PrayerKind = "ORACAO";

  /// <summary>
  /// Versão conhecida do log sincronizado de atividades.
  /// </summary>
  long Version { get; }

  /// <summary>
  /// Lista atual de atividades devocionais gravadas localmente.
  /// </summary>
  IReadOnlyList<LocalDevotionalActivity> Entries { get; }

  /// <summary>
  /// Carrega o histórico local de atividades do armazenamento do dispositivo.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Registra uma nova atividade no log local, ignorando identificadores já existentes.
  /// </summary>
  /// <param name="entry">Entrada de atividade a registrar.</param>
  Task AddAsync(LocalDevotionalActivity entry);

  /// <summary>
  /// Mescla entradas vindas do servidor preservando itens locais ainda não enviados e atualizando a versão.
  /// </summary>
  /// <param name="version">Nova versão confirmada pelo servidor.</param>
  /// <param name="remoteEntries">Entradas retornadas pela conta.</param>
  Task MergeRemoteAsync(long version, IReadOnlyList<LocalDevotionalActivity> remoteEntries);

  /// <summary>
  /// Indica se a leitura diária da data informada já foi registrada como concluída.
  /// </summary>
  /// <param name="date">Data civil da liturgia.</param>
  /// <returns><c>true</c> quando há registro de leitura diária para a data.</returns>
  bool HasLiturgyCompleted(DateOnly date) =>
    Entries.Any(e =>
      string.Equals(e.ActivityKind, LiturgyKind, StringComparison.OrdinalIgnoreCase)
      && e.ReferenceDate == date);

  /// <summary>
  /// Indica se a oração informada já foi marcada como rezada na data especificada.
  /// </summary>
  /// <param name="prayerId">Identificador da oração.</param>
  /// <param name="date">Data civil de referência.</param>
  /// <returns><c>true</c> quando há registro da oração na data informada.</returns>
  bool HasPrayerCompletedOn(string prayerId, DateOnly date) =>
    Entries.Any(e =>
      string.Equals(e.ActivityKind, PrayerKind, StringComparison.OrdinalIgnoreCase)
      && e.ReferenceDate == date
      && string.Equals(e.ReferenceId, prayerId, StringComparison.OrdinalIgnoreCase));
}
