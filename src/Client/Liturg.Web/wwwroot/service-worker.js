const CACHE = '__LITURG_SHELL_CACHE__';
const SHELL = __LITURG_SHELL_URLS__;

self.addEventListener('install', event => {
  event.waitUntil(
    caches.open(CACHE).then(cache => cache.addAll(SHELL)).then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', event => {
  event.waitUntil(
    caches.keys()
      .then(keys => Promise.all(keys.filter(key => key !== CACHE).map(key => caches.delete(key))))
      .then(() => self.clients.claim())
  );
});

function shouldIntercept(url, request) {
  if (url.origin !== self.location.origin) {
    return false;
  }

  if (request.method !== 'GET') {
    return false;
  }

  if (url.pathname === '/service-worker.js' || url.pathname.endsWith('/service-worker.js')) {
    return false;
  }

  return true;
}

function putInCache(request, response) {
  if (!response.ok || response.type !== 'basic' || response.bodyUsed) {
    return;
  }

  // O corpo só pode ser lido uma vez. Clona agora: respondWith consome
  // a resposta original enquanto caches.open ainda não resolveu.
  const copy = response.clone();
  caches.open(CACHE).then(cache => cache.put(request, copy)).catch(() => {});
}

self.addEventListener('fetch', event => {
  const url = new URL(event.request.url);

  if (!shouldIntercept(url, event.request)) {
    return;
  }

  if (event.request.mode === 'navigate') {
    event.respondWith(
      fetch(event.request)
        .then(response => {
          if (response.ok && url.pathname === '/') {
            putInCache(new Request('/'), response.clone());
          }

          return response;
        })
        .catch(() => caches.match('/'))
    );
    return;
  }

  event.respondWith(
    caches.match(event.request).then(cached => {
      const network = fetch(event.request).then(response => {
        putInCache(event.request, response);
        return response;
      });

      if (cached) {
        network.catch(() => { /* rede indisponível; mantém cópia em cache */ });
        return cached;
      }

      return network;
    })
  );
});