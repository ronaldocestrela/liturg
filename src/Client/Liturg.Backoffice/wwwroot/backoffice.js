window.liturgBackoffice = {
  getSessionItem: function (key) {
    try {
      return window.sessionStorage.getItem(key);
    } catch {
      return null;
    }
  },
  setSessionItem: function (key, value) {
    try {
      window.sessionStorage.setItem(key, value);
    } catch {
      // Ignora indisponibilidade de sessionStorage.
    }
  },
  removeSessionItem: function (key) {
    try {
      window.sessionStorage.removeItem(key);
    } catch {
      // Ignora indisponibilidade de sessionStorage.
    }
  },
  getLocalItem: function (key) {
    try {
      return window.localStorage.getItem(key);
    } catch {
      return null;
    }
  },
  setLocalItem: function (key, value) {
    try {
      window.localStorage.setItem(key, value);
    } catch {
      // Ignora indisponibilidade de localStorage.
    }
  },
  downloadBase64File: function (fileName, contentType, base64Content) {
    const binary = window.atob(base64Content);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
      bytes[i] = binary.charCodeAt(i);
    }
    const blob = new Blob([bytes], { type: contentType || "text/csv; charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName || "liturg-llm-export.csv";
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
};
