(() => {
    const key = 'covenant-media-theme';
    const root = document.documentElement;
    root.classList.add('js');
    // Run before styles load to avoid flashing the light theme on navigation.
    let theme = 'light';
    try {
        const saved = localStorage.getItem(key);
        if (saved === 'dark' || saved === 'light') theme = saved;
        else if (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) theme = 'dark';
    } catch { /* The toggle still works when browser storage is unavailable. */ }
    root.dataset.theme = theme;

    document.addEventListener('DOMContentLoaded', () => {
        const toggle = document.getElementById('theme-toggle');
        if (!toggle) return;
        const apply = value => {
            root.dataset.theme = value;
            toggle.setAttribute('aria-pressed', String(value === 'dark'));
            toggle.title = value === 'dark' ? 'Turn dark mode off' : 'Turn dark mode on';
        };
        apply(theme);
        toggle.hidden = false;
        toggle.addEventListener('click', () => {
            const value = root.dataset.theme === 'dark' ? 'light' : 'dark';
            apply(value);
            try { localStorage.setItem(key, value); } catch { }
        });
        window.addEventListener('storage', event => {
            if (event.key === key || event.key === null)
                apply(event.newValue === 'dark' ? 'dark' : 'light');
        });
    });
})();

