namespace Liturg.SharedKernel;

/// <summary>
/// Abstração de data corrente para regras litúrgicas e testes determinísticos.
/// </summary>
public interface IClock
{
  /// <summary>
  /// Data litúrgica de referência (calendário local do consumidor da porta).
  /// </summary>
  DateOnly Today { get; }
}