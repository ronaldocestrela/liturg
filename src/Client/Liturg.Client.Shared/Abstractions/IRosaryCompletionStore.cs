namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Registro local de uma conclusão de terço para histórico offline e sincronização append-only.
/// </summary>
/// <param name="Id">Identificador único gerado no cliente.</param>
/// <param name="RosaryKind">Token do tipo de terço (ex.: <c>SANTO_TERCO</c>, <c>DIVINA_MISERICORDIA</c>, <c>SAO_JOSE</c>).</param>
/// <param name="MysterySet">Token do conjunto de mistérios (ex.: <c>GOZOSOS</c>, <c>DOLOROSOS</c>, <c>GLORIOSOS</c>, <c>LUMINOSOS</c>).</param>
/// <param name="CompletedAtUtc">Instante em UTC no qual o terço foi concluído.</param>
public sealed record LocalRosaryCompletion(
  Guid Id,
  string RosaryKind,
  string MysterySet,
  DateTimeOffset CompletedAtUtc);

/// <summary>
/// Persistência local do histórico append-only de conclusões de terço com versão para sincronização.
/// </summary>
public interface IRosaryCompletionStore
{
  /// <summary>
  /// Versão conhecida do log sincronizado de conclusões.
  /// </summary>
  long Version { get; }

  /// <summary>
  /// Lista atual de conclusões gravadas localmente.
  /// </summary>
  IReadOnlyList<LocalRosaryCompletion> Entries { get; }

  /// <summary>
  /// Carrega o histórico local de conclusões do armazenamento do dispositivo.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Registra uma nova conclusão no log local, ignorando identificadores já existentes.
  /// </summary>
  /// <param name="entry">Entrada de conclusão a registrar.</param>
  Task AddAsync(LocalRosaryCompletion entry);

  /// <summary>
  /// Mescla entradas vindas do servidor preservando itens locais ainda não enviados e atualizando a versão.
  /// </summary>
  /// <param name="version">Nova versão confirmada pelo servidor.</param>
  /// <param name="remoteEntries">Entradas retornadas pela conta.</param>
  Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries);
}
