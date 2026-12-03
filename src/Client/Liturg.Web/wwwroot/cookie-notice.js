(function () {
  var key = "liturg.cookieConsent";
  var root = document.documentElement;

  function persist(value) {
    try {
      localStorage.setItem(key, value);
    } catch (e) {}
    root.dataset.cookieConsent = value;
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
    if (previous === "analytics") location.reload();
  });

  document.getElementById("cookie-analytics").addEventListener("click", function () {
    persist("analytics");
    loadAnalytics();
  });
})();
