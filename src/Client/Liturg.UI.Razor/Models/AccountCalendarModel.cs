namespace Liturg.UI.Razor.Models;

/// <summary>
/// Categoria visual de uma atividade devocional exibida no calendário da conta.
/// </summary>
public enum AccountCalendarActivityKind
{
  /// <summary>
  /// Leitura da Liturgia Diária marcada como concluída.
  /// </summary>
  LeituraDiaria,

  /// <summary>
  /// Terço guiado concluído.
  /// </summary>
  Terco,

  /// <summary>
  /// Oração tradicional marcada como rezada.
  /// </summary>
  Oracao,

  /// <summary>
  /// Dia concluído no Desafio de Leitura da Bíblia em 1 Ano.
  /// </summary>
  DesafioBiblia
}

/// <summary>
/// Representação visual de uma célula de dia na grade mensal do calendário.
/// </summary>
/// <param name="Date">Data civil representada pela célula.</param>
/// <param name="DayNumber">Número do dia no mês (1 a 31).</param>
/// <param name="IsCurrentMonth">Indica se a data pertence ao mês atualmente exibido.</param>
/// <param name="IsToday">Indica se a data corresponde ao dia atual.</param>
/// <param name="IsSelected">Indica se a data está selecionada pelo usuário.</param>
/// <param name="HasLiturgy">Indica se há leitura diária concluída nesta data.</param>
/// <param name="HasRosary">Indica se há terço rezado nesta data.</param>
/// <param name="HasPrayer">Indica se há oração marcada como feita nesta data.</param>
/// <param name="ActivityCount">Total de atividades registradas na data.</param>
/// <param name="HasBibleChallenge">Indica se há dia concluído do Desafio da Bíblia nesta data.</param>
public sealed record AccountCalendarDayModel(
  DateOnly Date,
  int DayNumber,
  bool IsCurrentMonth,
  bool IsToday,
  bool IsSelected,
  bool HasLiturgy,
  bool HasRosary,
  bool HasPrayer,
  int ActivityCount,
  bool HasBibleChallenge = false);

/// <summary>
/// Item individual de atividade devocional exibido na lista de detalhes do dia selecionado.
/// </summary>
/// <param name="Id">Identificador único do registro.</param>
/// <param name="Kind">Categoria da atividade.</param>
/// <param name="KindLabel">Rótulo legível em português da categoria.</param>
/// <param name="Title">Título da celebração, terço, oração ou dia do desafio realizado.</param>
/// <param name="TimeLabel">Horário local formatado (ex.: <c>08:30</c>).</param>
/// <param name="ReferenceId">Identificador opcional do recurso para referência.</param>
public sealed record AccountCalendarActivityItemModel(
  Guid Id,
  AccountCalendarActivityKind Kind,
  string KindLabel,
  string Title,
  string TimeLabel,
  string? ReferenceId = null);

/// <summary>
/// Estado completo da aba Calendário na página de Conta.
/// </summary>
/// <param name="Year">Ano atualmente exibido.</param>
/// <param name="Month">Mês atualmente exibido (1 a 12).</param>
/// <param name="MonthTitle">Título editorial do mês em português (ex.: <c>Dezembro de 2026</c>).</param>
/// <param name="SelectedDate">Data atualmente selecionada no calendário.</param>
/// <param name="SelectedDateLabel">Descrição legível da data selecionada (ex.: <c>7 de dezembro de 2026</c>).</param>
/// <param name="IsCurrentMonthToday">Indica se o mês exibido é o mês atual e o dia selecionado é hoje.</param>
/// <param name="ActiveDaysCount">Quantidade de dias distintos com ao menos uma atividade no mês exibido.</param>
/// <param name="LiturgyCount">Total de leituras diárias registradas no mês exibido.</param>
/// <param name="RosaryCount">Total de terços rezados no mês exibido.</param>
/// <param name="PrayerCount">Total de orações feitas no mês exibido.</param>
/// <param name="Days">Células da grade mensal (de domingo a sábado).</param>
/// <param name="SelectedDayActivities">Lista de atividades registradas no dia selecionado.</param>
/// <param name="BibleChallengeCount">Total de dias concluídos do Desafio da Bíblia registrados no mês exibido.</param>
public sealed record AccountCalendarModel(
  int Year,
  int Month,
  string MonthTitle,
  DateOnly SelectedDate,
  string SelectedDateLabel,
  bool IsCurrentMonthToday,
  int ActiveDaysCount,
  int LiturgyCount,
  int RosaryCount,
  int PrayerCount,
  IReadOnlyList<AccountCalendarDayModel> Days,
  IReadOnlyList<AccountCalendarActivityItemModel> SelectedDayActivities,
  int BibleChallengeCount = 0);
