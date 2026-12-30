namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo imutável de estado para a tela dedicada de Conta.
/// </summary>
/// <param name="IsAuthenticated">Indica se há sessão de conta ativa.</param>
/// <param name="DisplayName">Nome de exibição do usuário autenticado.</param>
/// <param name="Email">E-mail principal da conta autenticada.</param>
/// <param name="FavoritesCount">Quantidade de orações favoritas sincronizadas no dispositivo.</param>
/// <param name="IsBusy">Indica operação de autenticação em andamento.</param>
/// <param name="ErrorMessage">Mensagem amigável de erro exibida no formulário.</param>
/// <param name="BusySocialProvider">Provedor social atualmente em autenticação (<c>google</c>, <c>microsoft</c> ou <c>apple</c>), se houver.</param>
/// <param name="SelectedTab">Aba atualmente selecionada na página de Conta.</param>
/// <param name="Favorites">Lista de orações favoritas exibidas na aba Favoritos.</param>
/// <param name="Achievements">Lista de marcos devocionais exibidos na aba Conquistas.</param>
/// <param name="CompletedRosariesCount">Total de terços concluídos contabilizados localmente e na conta.</param>
/// <param name="EnabledSocialProviders">Provedores de login social habilitados no servidor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
/// <param name="Calendar">Estado da aba Calendário com atividades devocionais por dia e mês.</param>
/// <param name="Subscription">Estado da assinatura exibido na seção Assinatura da tela de Conta.</param>
/// <param name="BibleChallenge">Resumo opcional para o atalho do Desafio da Bíblia em 1 Ano na aba Informações.</param>
/// <param name="OfflineAudio">Estado opcional da seção de gerenciamento de áudios offline (exibida apenas no Mobile).</param>
/// <param name="PreferRegisterMode">Quando <c>true</c>, abre a tela de acesso deslogada já na aba de criação de conta.</param>
/// <param name="PendingActionNotice">Aviso discreto exibido quando há uma ação pendente que será concluída ao autenticar.</param>
public sealed record AccountScreenModel(
  bool IsAuthenticated,
  string? DisplayName = null,
  string? Email = null,
  int FavoritesCount = 0,
  bool IsBusy = false,
  string? ErrorMessage = null,
  string? BusySocialProvider = null,
  AccountTabKind SelectedTab = AccountTabKind.Perfil,
  IReadOnlyList<AccountFavoriteItemModel>? Favorites = null,
  IReadOnlyList<AccountAchievementModel>? Achievements = null,
  int CompletedRosariesCount = 0,
  IReadOnlyList<string>? EnabledSocialProviders = null,
  AccountCalendarModel? Calendar = null,
  AccountSubscriptionModel? Subscription = null,
  BibleChallengeShortcutModel? BibleChallenge = null,
  AccountOfflineAudioModel? OfflineAudio = null,
  bool PreferRegisterMode = false,
  string? PendingActionNotice = null);
