(() => {
  const installButton = document.querySelector('[data-app-install]');
  const helpDialog = document.querySelector('[data-install-help]');
  let installPrompt = null;
  const isInstalledApp = window.matchMedia('(display-mode: standalone), (display-mode: minimal-ui)').matches || window.navigator.standalone === true;

  if ('serviceWorker' in navigator && window.isSecureContext) {
    window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
  }

  if (!installButton) return;

  // Keep installation controls on the browser website, not inside the installed app.
  if (isInstalledApp) {
    installButton.hidden = true;
    return;
  }

  window.addEventListener('beforeinstallprompt', event => {
    event.preventDefault();
    installPrompt = event;
  });

  window.addEventListener('appinstalled', () => {
    installPrompt = null;
    installButton.hidden = true;
  });

  installButton.addEventListener('click', async () => {
    if (!installPrompt) {
      if (helpDialog?.showModal) helpDialog.showModal();
      return;
    }

    installButton.disabled = true;
    try {
      await installPrompt.prompt();
      const choice = await installPrompt.userChoice;
      if (choice?.outcome === 'accepted') installButton.hidden = true;
      installPrompt = null;
    } finally {
      installButton.disabled = false;
    }
  });

  helpDialog?.querySelectorAll('[data-install-help-close]').forEach(button => {
    button.addEventListener('click', () => helpDialog.close());
  });
  helpDialog?.addEventListener('click', event => {
    if (event.target === helpDialog) helpDialog.close();
  });
})();
