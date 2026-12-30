window.liturgStorage = {
  getItem: key => localStorage.getItem(key),
  setItem: (key, value) => localStorage.setItem(key, value),
  removeItem: key => localStorage.removeItem(key)
};

window.liturgTheme = {
  prefersDark: () =>
    typeof window !== 'undefined' &&
    window.matchMedia &&
    window.matchMedia('(prefers-color-scheme: dark)').matches
};

window.liturgShare = {
  share: async (title, text) => {
    if (navigator.share) {
      try {
        await navigator.share({ title, text });
        return 'shared';
      } catch (err) {
        if (err?.name === 'AbortError') {
          return 'cancelled';
        }
        /* falha não causada por cancelamento — tenta fallback na área de transferência */
      }
    }

    if (navigator.clipboard?.writeText) {
      try {
        await navigator.clipboard.writeText(text);
        return 'copied';
      } catch {
        /* sem permissão para área de transferência */
      }
    }

    return 'unavailable';
  }
};

window.liturgMeta = {
  update: (title, description, canonicalUrl) => {
    if (title) {
      document.title = title;
    }

    if (description) {
      let meta = document.querySelector('meta[name="description"]');
      if (!meta) {
        meta = document.createElement('meta');
        meta.setAttribute('name', 'description');
        document.head.appendChild(meta);
      }
      meta.setAttribute('content', description);
    }

    if (canonicalUrl) {
      let link = document.querySelector('link[rel="canonical"]');
      if (!link) {
        link = document.createElement('link');
        link.setAttribute('rel', 'canonical');
        document.head.appendChild(link);
      }
      link.setAttribute('href', canonicalUrl);
    }
  }
};

window.liturgExternalAuth = (() => {
  const APPLE_SDK_URL = 'https://appleid.cdn-apple.com/appleauth/static/jsapi/appleid/1/en_US/appleid.auth.js';
  let appleSdkPromise = null;

  function randomToken() {
    if (window.crypto?.randomUUID) {
      return window.crypto.randomUUID().replace(/-/g, '');
    }

    return `${Date.now()}${Math.random().toString(36).slice(2)}`;
  }

  function loadScriptOnce(src) {
    if (appleSdkPromise) {
      return appleSdkPromise;
    }

    appleSdkPromise = new Promise((resolve, reject) => {
      if (window.AppleID?.auth) {
        resolve();
        return;
      }

      const script = document.createElement('script');
      script.src = src;
      script.async = true;
      script.onload = () => resolve();
      script.onerror = () => {
        appleSdkPromise = null;
        reject(new Error('script_load_failed'));
      };
      document.head.appendChild(script);
    });
    return appleSdkPromise;
  }

  function openOidcPopup(authorizeUrl, expectedState) {
    return new Promise(resolve => {
      const width = 520;
      const height = 640;
      const left = Math.max(0, Math.round(window.screenX + (window.outerWidth - width) / 2));
      const top = Math.max(0, Math.round(window.screenY + (window.outerHeight - height) / 2));
      const popup = window.open(
        authorizeUrl,
        'liturg-external-auth',
        `width=${width},height=${height},left=${left},top=${top},popup=yes,noopener=no`);

      if (!popup) {
        resolve({ ok: false, idToken: null, errorCode: 'popup_blocked' });
        return;
      }

      let settled = false;
      const cleanup = () => {
        window.removeEventListener('message', onMessage);
        clearInterval(closeWatcher);
        clearTimeout(timeoutId);
      };

      const finish = result => {
        if (settled) {
          return;
        }
        settled = true;
        cleanup();
        try {
          if (!popup.closed) {
            popup.close();
          }
        } catch {
          /* janela já encerrada */
        }
        resolve(result);
      };

      const onMessage = event => {
        if (event.origin !== window.location.origin) {
          return;
        }

        const data = event.data;
        if (!data || data.type !== 'liturg:oidc-callback') {
          return;
        }

        if (data.state !== expectedState) {
          finish({ ok: false, idToken: null, errorCode: 'error' });
          return;
        }

        if (data.idToken) {
          finish({ ok: true, idToken: data.idToken, errorCode: null });
          return;
        }

        const code = data.error === 'access_denied' ? 'cancelled' : 'error';
        finish({ ok: false, idToken: null, errorCode: code });
      };

      const closeWatcher = setInterval(() => {
        if (popup.closed) {
          finish({ ok: false, idToken: null, errorCode: 'cancelled' });
        }
      }, 400);

      const timeoutId = setTimeout(() => {
        finish({ ok: false, idToken: null, errorCode: 'error' });
      }, 180000);

      window.addEventListener('message', onMessage);
    });
  }

  async function acquireAppleIdToken(clientId) {
    try {
      await loadScriptOnce(APPLE_SDK_URL);
    } catch {
      return { ok: false, idToken: null, errorCode: navigator.onLine ? 'error' : 'offline' };
    }

    if (!window.AppleID?.auth) {
      return { ok: false, idToken: null, errorCode: 'error' };
    }

    try {
      window.AppleID.auth.init({
        clientId,
        scope: 'name email',
        redirectURI: `${window.location.origin}/conta-callback.html`,
        state: randomToken(),
        nonce: randomToken(),
        usePopup: true
      });
      const response = await window.AppleID.auth.signIn();
      const idToken = response?.authorization?.id_token;
      return idToken
        ? { ok: true, idToken, errorCode: null }
        : { ok: false, idToken: null, errorCode: 'error' };
    } catch (err) {
      const code = err?.error === 'popup_closed_by_user' ? 'cancelled' : 'error';
      return { ok: false, idToken: null, errorCode: code };
    }
  }

  return {
    acquireIdToken: async (provider, clientId) => {
      if (typeof navigator !== 'undefined' && navigator.onLine === false) {
        return { ok: false, idToken: null, errorCode: 'offline' };
      }

      const normalized = (provider || '').toLowerCase();
      if (normalized === 'apple') {
        return await acquireAppleIdToken(clientId);
      }

      const state = randomToken();
      const nonce = randomToken();
      const redirectUri = `${window.location.origin}/conta-callback.html`;
      const params = new URLSearchParams({
        client_id: clientId,
        redirect_uri: redirectUri,
        response_type: 'id_token',
        scope: 'openid email profile',
        nonce,
        state
      });

      if (normalized === 'google') {
        params.set('prompt', 'select_account');
        return await openOidcPopup(
          `https://accounts.google.com/o/oauth2/v2/auth?${params.toString()}`,
          state);
      }

      if (normalized === 'microsoft') {
        params.set('response_mode', 'fragment');
        params.set('prompt', 'select_account');
        return await openOidcPopup(
          `https://login.microsoftonline.com/common/oauth2/v2.0/authorize?${params.toString()}`,
          state);
      }

      return { ok: false, idToken: null, errorCode: 'error' };
    }
  };
})();

window.liturgAudio = (() => {
  let audio = null;
  let dotNetRef = null;
  let pendingSeekSeconds = 0;

  function safeInvoke(method, ...args) {
    if (!dotNetRef) {
      return;
    }

    try {
      dotNetRef.invokeMethodAsync(method, ...args);
    } catch {
      /* instância .NET já descartada */
    }
  }

  function updateMediaSessionMetadata(title, subtitle) {
    if (typeof navigator === 'undefined' || !('mediaSession' in navigator) || typeof MediaMetadata === 'undefined') {
      return;
    }

    try {
      navigator.mediaSession.metadata = new MediaMetadata({
        title: title || 'Narração LITURG',
        artist: 'LITURG',
        album: subtitle || 'Liturgia e Escritura',
        artwork: [
          { src: '/_content/Liturg.UI.Razor/marca/icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: '/_content/Liturg.UI.Razor/marca/icon-512.png', sizes: '512x512', type: 'image/png' }
        ]
      });
    } catch {
      /* navegador sem suporte completo a MediaMetadata */
    }
  }

  function bindMediaSessionHandlers() {
    if (typeof navigator === 'undefined' || !('mediaSession' in navigator)) {
      return;
    }

    const actions = [
      ['play', () => safeInvoke('OnRemotePlay')],
      ['pause', () => safeInvoke('OnRemotePause')],
      ['previoustrack', () => safeInvoke('OnRemotePrevious')],
      ['nexttrack', () => safeInvoke('OnRemoteNext')],
      ['seekbackward', details => safeInvoke('OnRemoteSeekRelative', -(details?.seekOffset || 15))],
      ['seekforward', details => safeInvoke('OnRemoteSeekRelative', details?.seekOffset || 15)]
    ];

    for (const [action, handler] of actions) {
      try {
        navigator.mediaSession.setActionHandler(action, handler);
      } catch {
        /* ação não suportada neste navegador */
      }
    }
  }

  function ensureAudio() {
    if (audio) {
      return audio;
    }

    audio = new Audio();
    audio.preload = 'metadata';

    audio.addEventListener('loadedmetadata', () => {
      const duration = Number.isFinite(audio.duration) ? audio.duration : 0;
      safeInvoke('OnDurationChanged', duration);
      if (pendingSeekSeconds > 0 && duration > 0) {
        audio.currentTime = Math.min(pendingSeekSeconds, Math.max(0, duration - 0.5));
        pendingSeekSeconds = 0;
      }
    });

    audio.addEventListener('timeupdate', () => {
      safeInvoke('OnTimeUpdate', Number.isFinite(audio.currentTime) ? audio.currentTime : 0);
    });

    audio.addEventListener('playing', () => {
      safeInvoke('OnPlayStateChanged', true, false);
      if (typeof navigator !== 'undefined' && 'mediaSession' in navigator) {
        try {
          navigator.mediaSession.playbackState = 'playing';
        } catch { /* ignorado */ }
      }
    });

    audio.addEventListener('pause', () => {
      safeInvoke('OnPlayStateChanged', false, false);
      if (typeof navigator !== 'undefined' && 'mediaSession' in navigator) {
        try {
          navigator.mediaSession.playbackState = 'paused';
        } catch { /* ignorado */ }
      }
    });

    audio.addEventListener('waiting', () => {
      safeInvoke('OnBufferingChanged', true);
    });

    audio.addEventListener('canplay', () => {
      safeInvoke('OnBufferingChanged', false);
    });

    audio.addEventListener('ended', () => {
      safeInvoke('OnTrackEnded');
    });

    audio.addEventListener('error', () => {
      const code = audio?.error?.code || 0;
      safeInvoke('OnMediaError', code);
    });

    bindMediaSessionHandlers();
    return audio;
  }

  return {
    init: ref => {
      dotNetRef = ref;
      ensureAudio();
    },

    loadTrack: async (url, title, subtitle, rate, autoPlay, startPositionSeconds) => {
      const el = ensureAudio();
      pendingSeekSeconds = startPositionSeconds > 0 ? startPositionSeconds : 0;
      el.pause();
      el.src = url;
      el.playbackRate = rate || 1.0;
      el.load();
      updateMediaSessionMetadata(title, subtitle);

      if (autoPlay) {
        try {
          await el.play();
        } catch (err) {
          if (err?.name !== 'AbortError') {
            safeInvoke('OnPlayStateChanged', false, false);
          }
        }
      }
    },

    play: async () => {
      const el = ensureAudio();
      try {
        await el.play();
      } catch (err) {
        if (err?.name !== 'AbortError') {
          safeInvoke('OnPlayStateChanged', false, false);
        }
      }
    },

    pause: () => {
      if (audio) {
        audio.pause();
      }
    },

    seek: seconds => {
      if (!audio) {
        return;
      }

      const duration = Number.isFinite(audio.duration) ? audio.duration : 0;
      const clamped = duration > 0
        ? Math.max(0, Math.min(seconds, duration))
        : Math.max(0, seconds);
      audio.currentTime = clamped;
      safeInvoke('OnTimeUpdate', clamped);
    },

    setPlaybackRate: rate => {
      if (audio) {
        audio.playbackRate = rate || 1.0;
      }
    },

    stop: () => {
      if (!audio) {
        return;
      }

      pendingSeekSeconds = 0;
      audio.pause();
      audio.removeAttribute('src');
      audio.load();
      if (typeof navigator !== 'undefined' && 'mediaSession' in navigator) {
        try {
          navigator.mediaSession.playbackState = 'none';
        } catch { /* ignorado */ }
      }
    },

    dispose: () => {
      if (audio) {
        audio.pause();
        audio.removeAttribute('src');
        audio.load();
        audio = null;
      }

      dotNetRef = null;
    }
  };
})();