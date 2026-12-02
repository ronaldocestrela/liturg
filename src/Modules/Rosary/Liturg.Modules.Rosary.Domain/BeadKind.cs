namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Espécie de conta no arco do terço para feedback visual e háptico.
/// </summary>
public enum BeadKind
{
  /// <summary>Cruz ou abertura na cruz.</summary>
  IntroCross,

  /// <summary>Conta de introdução após a cruz.</summary>
  IntroBead,

  /// <summary>Anúncio de um mistério mariano.</summary>
  MysteryAnnounce,

  /// <summary>Pai-Nosso de uma dezena.</summary>
  DecadePater,

  /// <summary>Ave-Maria de uma dezena.</summary>
  DecadeAve,

  /// <summary>Glória e jaculatória ao fim da dezena.</summary>
  DecadeGlory,

  /// <summary>Encerramento do terço.</summary>
  Closing
}