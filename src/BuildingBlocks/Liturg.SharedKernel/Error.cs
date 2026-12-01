namespace Liturg.SharedKernel;

/// <summary>
/// Detalhe de falha em operações que retornam <see cref="Result"/> ou <see cref="Result{T}"/>.
/// </summary>
/// <param name="Code">Identificador estável para logs e contratos.</param>
/// <param name="Message">Mensagem legível em português do Brasil.</param>
/// <param name="ErrorType">Classificação usada para mapeamento HTTP e tratamento na Api.</param>
public readonly record struct Error(string Code, string Message, ErrorType ErrorType);