namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo imutável de estado para a tela dedicada de Conta.
/// </summary>
/// <param name="IsAuthenticated">Indica se há sessão de conta ativa.</param>
/// <param name="DisplayName">Nome de exibição do usuário autenticado.</param>
/// <param name="Email">E-mail principal da conta autenticada.</param>
/// <param name="FavoritesCount">Quantidade de orações favoritas sincronizadas no dispositivo.</param>
/// <param name="HasSyncConflict">Indica se existe conflito de sincronização pendente de escolha.</param>
/// <param name="ConflictDocumentTitle">Título do documento em conflito.</param>
/// <param name="ConflictDeviceSummary">Resumo da cópia local no aparelho.</param>
/// <param name="ConflictAccountSummary">Resumo da cópia armazenada na conta.</param>
/// <param name="IsBusy">Indica operação de autenticação em andamento.</param>
/// <param name="ErrorMessage">Mensagem amigável de erro exibida no formulário.</param>
/// <param name="BusySocialProvider">Provedor social atualmente em autenticação (<c>google</c>, <c>microsoft</c> ou <c>apple</c>), se houver.</param>
/// <param name="SelectedTab">Aba atualmente selecionada na página de Conta.</param>
/// <param name="Favorites">Lista de orações favoritas exibidas na aba Favoritos.</param>
/// <param name="Achievements">Lista de marcos devocionais exibidos na aba Conquistas.</param>
/// <param name="CompletedRosariesCount">Total de terços concluídos contabilizados localmente e na conta.</param>
public sealed record AccountScreenModel(
  bool IsAuthenticated,
  string? DisplayName = null,
  string? Email = null,
  int FavoritesCount = 0,
  bool HasSyncConflict = false,
  string? ConflictDocumentTitle = null,
  string? ConflictDeviceSummary = null,
  string? ConflictAccountSummary = null,
  bool IsBusy = false,
  string? ErrorMessage = null,
  string? BusySocialProvider = null,
  AccountTabKind SelectedTab = AccountTabKind.Perfil,
  IReadOnlyList<AccountFavoriteItemModel>? Favorites = null,
  IReadOnlyList<AccountAchievementModel>? Achievements = null,
  int CompletedRosariesCount = 0);
