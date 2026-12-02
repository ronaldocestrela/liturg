using Liturg.SharedKernel;

namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Erros previsíveis do módulo Rosary.
/// </summary>
public static class RosaryErrors
{
  /// <summary>
  /// Índice de passo fora do roteiro.
  /// </summary>
  public static Error StepOutOfRange { get; } =
    new("rosary.step_out_of_range", "O índice do passo está fora do roteiro.", ErrorType.Validation);

  /// <summary>
  /// Tipo de terço desconhecido na API.
  /// </summary>
  public static Error UnknownRosaryType { get; } =
    new("rosary.type_unknown", "Tipo de terço desconhecido.", ErrorType.Validation);

  /// <summary>
  /// Conjunto de mistérios desconhecido na API.
  /// </summary>
  public static Error UnknownMysterySet { get; } =
    new("rosary.mystery_set_unknown", "Conjunto de mistérios desconhecido.", ErrorType.Validation);

  /// <summary>
  /// Parâmetro conjunto não se aplica ao tipo informado.
  /// </summary>
  public static Error MysterySetNotApplicable { get; } =
    new("rosary.mystery_set_not_applicable",
      "Este tipo de terço não utiliza conjunto de mistérios marianos.",
      ErrorType.Validation);

  /// <summary>
  /// Data obrigatória ausente quando o conjunto não foi informado.
  /// </summary>
  public static Error DateRequired { get; } =
    new("rosary.date_required", "O parâmetro data é obrigatório quando conjunto não é informado.", ErrorType.Validation);
}