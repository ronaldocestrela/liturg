namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Compartilhamento de texto (Web Share API ou folha nativa).
/// </summary>
public interface IShareService
{
  /// <summary>
  /// Compartilha texto da liturgia.
  /// </summary>
  Task ShareLiturgyAsync(string text);

  /// <summary>
  /// Compartilha texto de oração.
  /// </summary>
  Task SharePrayerAsync(string title, string text);
}