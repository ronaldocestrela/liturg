namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Salmo responsorial do dia.
/// </summary>
/// <param name="Reference">Referência do salmo.</param>
/// <param name="Refrain">Refrão ou aclamação.</param>
/// <param name="Text">Texto do salmo.</param>
public sealed record LiturgyPsalm(string Reference, string Refrain, string Text);