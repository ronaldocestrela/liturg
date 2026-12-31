namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Opções de configuração do Google AdSense lidas do ambiente ou <c>appsettings.json</c> (ADR-0058).
/// </summary>
public sealed class AdSenseOptions
{
  /// <summary>
  /// Nome da seção de configuração.
  /// </summary>
  public const string SectionName = "AdSense";

  /// <summary>
  /// Identificador do editor no Google AdSense (ex.: <c>ca-pub-6538169713515319</c>).
  /// </summary>
  public string? PublisherId { get; set; }

  /// <summary>
  /// Mapa entre a chave lógica do slot (ver <see cref="AdSlotKeys"/>) e o <c>data-ad-slot</c> cadastrado no AdSense.
  /// Slots ausentes ou vazios não são renderizados.
  /// </summary>
  public Dictionary<string, string> Slots { get; set; } = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Obtém o <c>data-ad-slot</c> configurado para a chave informada, ou <c>null</c> quando não configurado.
  /// </summary>
  /// <param name="slotKey">Chave lógica do slot.</param>
  /// <returns>Identificador do bloco de anúncio ou <c>null</c>.</returns>
  public string? GetSlotId(string? slotKey)
  {
    if (string.IsNullOrWhiteSpace(slotKey))
    {
      return null;
    }

    foreach (var pair in Slots)
    {
      if (pair.Key.Equals(slotKey, StringComparison.OrdinalIgnoreCase)
          && !string.IsNullOrWhiteSpace(pair.Value))
      {
        return pair.Value.Trim();
      }
    }

    return null;
  }
}

/// <summary>
/// Chaves lógicas padronizadas dos blocos de anúncio permitidos na versão Web (ADR-0058).
/// </summary>
public static class AdSlotKeys
{
  /// <summary>Slot discreto no rodapé do conteúdo da Liturgia Diária.</summary>
  public const string LiturgyFooter = "LiturgyFooter";

  /// <summary>Slot discreto no rodapé da lista de Orações.</summary>
  public const string PrayersListFooter = "PrayersListFooter";

  /// <summary>Slot discreto no rodapé da página de detalhe de uma Oração.</summary>
  public const string PrayerDetailFooter = "PrayerDetailFooter";

  /// <summary>Slot discreto no rodapé do hub de Terços.</summary>
  public const string RosaryHubFooter = "RosaryHubFooter";

  /// <summary>Slot discreto no rodapé da página de leitura da Bíblia.</summary>
  public const string BibleFooter = "BibleFooter";
}

/// <summary>
/// Contexto enviado por uma página ao avaliar se um <c>AdSlot</c> pode ser renderizado (Política Google 10502938).
/// </summary>
/// <param name="SlotKey">Chave lógica do bloco de anúncio (ver <see cref="AdSlotKeys"/>).</param>
/// <param name="CurrentPath">Rota ou URI atual da página.</param>
/// <param name="IsContentLoaded">Indica que o carregamento assíncrono já foi concluído (sem spinner/skeleton).</param>
/// <param name="HasMeaningfulContent">Indica que há conteúdo editorial real renderizado (sem erro ou estado vazio).</param>
/// <param name="IsPageOffline">Indica que a página está operando em Modo offline ou fallback local.</param>
public sealed record AdSlotEvaluationRequest(
  string SlotKey,
  string? CurrentPath,
  bool IsContentLoaded,
  bool HasMeaningfulContent,
  bool IsPageOffline = false);

/// <summary>
/// Contrato compartilhado de exibição de anúncios na Web (Google AdSense), garantindo bloqueio absoluto
/// no host Mobile (.NET MAUI), para assinantes pagos, em modo offline, sem consentimento LGPD e em telas sem conteúdo (ADR-0058).
/// </summary>
public interface IAdService
{
  /// <summary>
  /// Indica se o host atual é o cliente Web (WASM). Deve ser <c>false</c> no <c>Liturg.Mobile</c> e no SSR puro.
  /// </summary>
  bool IsWebHost { get; }

  /// <summary>
  /// Indica se o host e a sessão atual permitem anúncios Web (host Web, consentimento LGPD, não-assinante e online).
  /// </summary>
  bool CanShowWebAds { get; }

  /// <summary>
  /// Indica se o navegador está online no momento.
  /// </summary>
  bool IsOnline { get; }

  /// <summary>
  /// Indica se o usuário concedeu consentimento expresso para análise e anúncios (LGPD).
  /// </summary>
  bool HasAnalyticsConsent { get; }

  /// <summary>
  /// Indica se o usuário possui assinatura paga ativa (anúncios suprimidos).
  /// </summary>
  bool IsPremiumUser { get; }

  /// <summary>
  /// Identificador do editor no Google AdSense configurado para o host Web.
  /// </summary>
  string? PublisherId { get; }

  /// <summary>
  /// Disparado quando o estado de elegibilidade muda (ex.: consentimento, assinatura ou conectividade).
  /// </summary>
  event Action? Changed;

  /// <summary>
  /// Resolve o <c>data-ad-slot</c> configurado para a chave lógica informada.
  /// </summary>
  /// <param name="slotKey">Chave lógica do slot.</param>
  /// <returns>Identificador do bloco de anúncio ou <c>null</c> se não configurado.</returns>
  string? ResolveSlotId(string slotKey);

  /// <summary>
  /// Avalia todas as condições obrigatórias da Política 10502938 antes de renderizar um slot de anúncio.
  /// </summary>
  /// <param name="request">Contexto da página e do slot.</param>
  /// <returns><c>true</c> somente quando todas as condições forem atendidas.</returns>
  bool CanRenderSlot(AdSlotEvaluationRequest request);

  /// <summary>
  /// Sincroniza o estado local (consentimento LGPD, conectividade e supressão) com o ambiente do navegador.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task RefreshStateAsync(CancellationToken cancellationToken = default);

  /// <summary>
  /// Garante o carregamento sob demanda do script do AdSense e solicita o preenchimento do elemento <c>&lt;ins&gt;</c>.
  /// </summary>
  /// <param name="slotElementId">Atributo <c>id</c> do elemento DOM do slot.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task RequestSlotRenderAsync(string slotElementId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementação nula de <see cref="IAdService"/> para hosts onde AdSense é proibido ou inativo (<c>Liturg.Mobile</c>, SSR e testes).
/// </summary>
public sealed class NullAdService : IAdService
{
  /// <inheritdoc />
  public bool IsWebHost => false;

  /// <inheritdoc />
  public bool CanShowWebAds => false;

  /// <inheritdoc />
  public bool IsOnline => false;

  /// <inheritdoc />
  public bool HasAnalyticsConsent => false;

  /// <inheritdoc />
  public bool IsPremiumUser => false;

  /// <inheritdoc />
  public string? PublisherId => null;

  /// <inheritdoc />
  public event Action? Changed
  {
    add { }
    remove { }
  }

  /// <inheritdoc />
  public string? ResolveSlotId(string slotKey) => null;

  /// <inheritdoc />
  public bool CanRenderSlot(AdSlotEvaluationRequest request) => false;

  /// <inheritdoc />
  public Task RefreshStateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

  /// <inheritdoc />
  public Task RequestSlotRenderAsync(string slotElementId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
