using Liturg.Client.Shared.Abstractions;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Construtor puro do modelo visual da aba Calendário em <c>/conta</c>, unificando conclusões de terço
/// e registros de leitura diária e orações feitas de forma compatível com globalização invariante no WASM.
/// </summary>
public static class AccountCalendarBuilder
{
  private static readonly string[] MonthNamesCapitalized =
  [
    string.Empty,
    "Janeiro",
    "Fevereiro",
    "Março",
    "Abril",
    "Maio",
    "Junho",
    "Julho",
    "Agosto",
    "Setembro",
    "Outubro",
    "Novembro",
    "Dezembro"
  ];

  private static readonly string[] MonthNamesLower =
  [
    string.Empty,
    "janeiro",
    "fevereiro",
    "março",
    "abril",
    "maio",
    "junho",
    "julho",
    "agosto",
    "setembro",
    "outubro",
    "novembro",
    "dezembro"
  ];

  /// <summary>
  /// Constrói o modelo mensal do calendário e a lista de atividades do dia selecionado.
  /// </summary>
  /// <param name="year">Ano exibido.</param>
  /// <param name="month">Mês exibido (1 a 12).</param>
  /// <param name="selectedDate">Data atualmente selecionada.</param>
  /// <param name="today">Data atual de referência.</param>
  /// <param name="rosaryCompletions">Histórico de conclusões de terço.</param>
  /// <param name="devotionalActivities">Histórico de leituras diárias e orações feitas.</param>
  /// <param name="timeZone">Fuso horário opcional para exibição de horários locais (padrão: <see cref="TimeZoneInfo.Local"/>).</param>
  /// <returns>Modelo imutável pronto para renderização em <c>AccountScreen</c>.</returns>
  public static AccountCalendarModel Build(
    int year,
    int month,
    DateOnly selectedDate,
    DateOnly today,
    IReadOnlyList<LocalRosaryCompletion> rosaryCompletions,
    IReadOnlyList<LocalDevotionalActivity> devotionalActivities,
    TimeZoneInfo? timeZone = null)
  {
    var tz = timeZone ?? TimeZoneInfo.Local;
    var byDate = new Dictionary<DateOnly, List<UnifiedEntry>>();
    var seenIds = new HashSet<Guid>();

    foreach (var completion in rosaryCompletions)
    {
      if (!seenIds.Add(completion.Id))
      {
        continue;
      }

      var localTime = TimeZoneInfo.ConvertTime(completion.CompletedAtUtc, tz);
      var date = DateOnly.FromDateTime(localTime.Date);
      AddEntry(
        byDate,
        date,
        new UnifiedEntry(
          completion.Id,
          AccountCalendarActivityKind.Terco,
          "Terço rezado",
          FormatRosaryTitle(completion.RosaryKind, completion.MysterySet),
          FormatTime(localTime),
          completion.CompletedAtUtc,
          completion.RosaryKind));
    }

    foreach (var activity in devotionalActivities)
    {
      if (!seenIds.Add(activity.Id))
      {
        continue;
      }

      var localTime = TimeZoneInfo.ConvertTime(activity.CompletedAtUtc, tz);
      var kind = ParseActivityKind(activity.ActivityKind);
      var kindLabel = kind switch
      {
        AccountCalendarActivityKind.LeituraDiaria => "Leitura diária",
        AccountCalendarActivityKind.Oracao => "Oração feita",
        AccountCalendarActivityKind.DesafioBiblia => "Desafio da Bíblia",
        _ => "Terço rezado"
      };

      AddEntry(
        byDate,
        activity.ReferenceDate,
        new UnifiedEntry(
          activity.Id,
          kind,
          kindLabel,
          activity.Title,
          FormatTime(localTime),
          activity.CompletedAtUtc,
          activity.ReferenceId));
    }

    var firstOfMonth = new DateOnly(year, month, 1);
    var daysInMonth = DateTime.DaysInMonth(year, month);
    var lastOfMonth = new DateOnly(year, month, daysInMonth);

    // Grade semanal de domingo (0) a sábado (6).
    var leadingDays = (int)firstOfMonth.DayOfWeek;
    var gridStart = firstOfMonth.AddDays(-leadingDays);
    var trailingDays = 6 - (int)lastOfMonth.DayOfWeek;
    var gridEnd = lastOfMonth.AddDays(trailingDays);

    var cells = new List<AccountCalendarDayModel>();
    var activeDaysCount = 0;
    var liturgyCount = 0;
    var rosaryCount = 0;
    var prayerCount = 0;
    var bibleChallengeCount = 0;

    for (var cursor = gridStart; cursor <= gridEnd; cursor = cursor.AddDays(1))
    {
      var isCurrentMonth = cursor.Year == year && cursor.Month == month;
      var dayEntries = byDate.TryGetValue(cursor, out var list) ? list : [];

      var hasLiturgy = dayEntries.Any(e => e.Kind == AccountCalendarActivityKind.LeituraDiaria);
      var hasRosary = dayEntries.Any(e => e.Kind == AccountCalendarActivityKind.Terco);
      var hasPrayer = dayEntries.Any(e => e.Kind == AccountCalendarActivityKind.Oracao);
      var hasBibleChallenge = dayEntries.Any(e => e.Kind == AccountCalendarActivityKind.DesafioBiblia);

      if (isCurrentMonth && dayEntries.Count > 0)
      {
        activeDaysCount++;
        liturgyCount += dayEntries.Count(e => e.Kind == AccountCalendarActivityKind.LeituraDiaria);
        rosaryCount += dayEntries.Count(e => e.Kind == AccountCalendarActivityKind.Terco);
        prayerCount += dayEntries.Count(e => e.Kind == AccountCalendarActivityKind.Oracao);
        bibleChallengeCount += dayEntries.Count(e => e.Kind == AccountCalendarActivityKind.DesafioBiblia);
      }

      cells.Add(new AccountCalendarDayModel(
        Date: cursor,
        DayNumber: cursor.Day,
        IsCurrentMonth: isCurrentMonth,
        IsToday: cursor == today,
        IsSelected: cursor == selectedDate,
        HasLiturgy: hasLiturgy,
        HasRosary: hasRosary,
        HasPrayer: hasPrayer,
        ActivityCount: dayEntries.Count,
        HasBibleChallenge: hasBibleChallenge));
    }

    var selectedActivities = byDate.TryGetValue(selectedDate, out var selectedList)
      ? selectedList
        .OrderByDescending(e => e.CompletedAtUtc)
        .Select(e => new AccountCalendarActivityItemModel(
          e.Id,
          e.Kind,
          e.KindLabel,
          e.Title,
          e.TimeLabel,
          e.ReferenceId))
        .ToList()
      : [];

    var monthTitle = $"{MonthNamesCapitalized[month]} de {year}";
    var selectedDateLabel = $"{selectedDate.Day} de {MonthNamesLower[selectedDate.Month]} de {selectedDate.Year}";
    var isCurrentMonthToday = year == today.Year && month == today.Month && selectedDate == today;

    return new AccountCalendarModel(
      Year: year,
      Month: month,
      MonthTitle: monthTitle,
      SelectedDate: selectedDate,
      SelectedDateLabel: selectedDateLabel,
      IsCurrentMonthToday: isCurrentMonthToday,
      ActiveDaysCount: activeDaysCount,
      LiturgyCount: liturgyCount,
      RosaryCount: rosaryCount,
      PrayerCount: prayerCount,
      Days: cells,
      SelectedDayActivities: selectedActivities,
      BibleChallengeCount: bibleChallengeCount);
  }

  private static void AddEntry(
    Dictionary<DateOnly, List<UnifiedEntry>> byDate,
    DateOnly date,
    UnifiedEntry entry)
  {
    if (!byDate.TryGetValue(date, out var list))
    {
      list = [];
      byDate[date] = list;
    }

    list.Add(entry);
  }

  private static AccountCalendarActivityKind ParseActivityKind(string? kind) =>
    kind?.Trim().ToUpperInvariant() switch
    {
      IDevotionalActivityStore.LiturgyKind => AccountCalendarActivityKind.LeituraDiaria,
      IDevotionalActivityStore.PrayerKind => AccountCalendarActivityKind.Oracao,
      IDevotionalActivityStore.BibleChallengeKind => AccountCalendarActivityKind.DesafioBiblia,
      _ => AccountCalendarActivityKind.Terco
    };

  private static string FormatRosaryTitle(string rosaryKind, string mysterySet)
  {
    var kindToken = rosaryKind?.Trim().ToUpperInvariant();
    if (kindToken == "DIVINA_MISERICORDIA")
    {
      return "Terço da Divina Misericórdia";
    }

    if (kindToken == "SAO_JOSE")
    {
      return "Terço de São José";
    }

    var mysteryLabel = mysterySet?.Trim().ToUpperInvariant() switch
    {
      "GOZOSOS" => "Mistérios Gozosos",
      "DOLOROSOS" => "Mistérios Dolorosos",
      "GLORIOSOS" => "Mistérios Gloriosos",
      "LUMINOSOS" => "Mistérios Luminosos",
      _ => null
    };

    return mysteryLabel is null ? "Santo Terço" : $"Santo Terço • {mysteryLabel}";
  }

  private static string FormatTime(DateTimeOffset localTime) =>
    $"{localTime.Hour:00}:{localTime.Minute:00}";

  private sealed record UnifiedEntry(
    Guid Id,
    AccountCalendarActivityKind Kind,
    string KindLabel,
    string Title,
    string TimeLabel,
    DateTimeOffset CompletedAtUtc,
    string? ReferenceId);
}
