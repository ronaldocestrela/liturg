(function () {
  var key = "liturg.cookieConsent";
  var root = document.documentElement;

  function persist(value) {
    try {
      localStorage.setItem(key, value);
    } catch (e) {}
    root.dataset.cookieConsent = value;
    try {
      window.dispatchEvent(new CustomEvent("liturg:cookie-consent-changed", { detail: { consent: value } }));
    } catch (e) {}
  }

  function loadAnalytics() {
    if (window.__liturgAnalytics) return;
    window.__liturgAnalytics = true;
    window.dataLayer = window.dataLayer || [];
    window.gtag = window.gtag || function () { dataLayer.push(arguments); };
    window.gtag("js", new Date());
    var script = document.createElement("script");
    script.async = true;
    script.src = "https://www.googletagmanager.com/gtm.js?id=GTM-WQMGTBPX";
    document.head.appendChild(script);
  }

  document.getElementById("cookie-necessary").addEventListener("click", function () {
    var previous = root.dataset.cookieConsent;
    persist("necessary");
    if (window.liturgAds && typeof window.liturgAds.clearSlots === "function") {
      window.liturgAds.clearSlots();
    }
    if (previous === "analytics") location.reload();
  });

  document.getElementById("cookie-analytics").addEventListener("click", function () {
    persist("analytics");
    loadAnalytics();
    // Anúncios Google AdSense são carregados sob demanda exclusivamente pelos componentes AdSlot
    // em rotas de conteúdo permitidas, quando online e para não-assinantes (ADR-0058).
  });
})();
