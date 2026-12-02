window.liturgStorage = {
  getItem: key => localStorage.getItem(key),
  setItem: (key, value) => localStorage.setItem(key, value),
  removeItem: key => localStorage.removeItem(key)
};

window.liturgShare = {
  share: async (title, text) => {
    if (navigator.share) {
      try {
        await navigator.share({ title, text });
        return;
      } catch {
        /* usuário cancelou ou falhou */
      }
    }

    if (navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text);
    }
  }
};