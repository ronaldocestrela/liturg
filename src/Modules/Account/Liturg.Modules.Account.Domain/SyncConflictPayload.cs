namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Corpo retornado em conflito de sincronização (422).
/// </summary>
/// <typeparam name="T">Tipo do documento em conflito.</typeparam>
/// <param name="Server">Cópia do servidor.</param>
/// <param name="Client">Cópia recusada do cliente.</param>
public sealed record SyncConflictPayload<T>(T Server, T Client);