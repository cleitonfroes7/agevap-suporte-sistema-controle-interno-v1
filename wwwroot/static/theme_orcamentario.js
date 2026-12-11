(() => {
    const palettes = ['original', 'oceano', 'floresta', 'ameixa', 'terracota', 'ardosia', 'aurora', 'safira', 'oliva', 'lago', 'rubi', 'lavanda', 'cerrado', 'brisa', 'cacau', 'boreal'];
    const root = document.documentElement;
    let palette = 'original';
    let dark = false;
    try {
        const saved = localStorage.getItem('ci-palette');
        if (palettes.includes(saved)) palette = saved;
        dark = localStorage.getItem('ci-theme') === 'dark';
    } catch { /* The default remains usable when browser storage is unavailable. */ }

    function apply() {
        root.dataset.palette = palette;
        root.dataset.theme = dark ? 'dark' : 'light';
        root.classList.toggle('dark', dark);
        const select = document.getElementById('ciPalette');
        if (select) select.value = palette;
        const toggle = document.getElementById('ciThemeToggle');
        if (toggle) {
            const label = dark ? 'Ativar modo claro' : 'Ativar modo escuro';
            toggle.setAttribute('aria-label', label);
            toggle.setAttribute('title', label);
            toggle.setAttribute('aria-pressed', String(dark));
            toggle.querySelector('i').className = `fas fa-${dark ? 'sun' : 'moon'}`;
        }
        try {
            localStorage.setItem('ci-palette', palette);
            localStorage.setItem('ci-theme', dark ? 'dark' : 'light');
        } catch { }
        window.dispatchEvent(new CustomEvent('ci:themechange'));
    }
    apply();
    document.addEventListener('DOMContentLoaded', () => {
        apply();
        document.getElementById('ciPalette')?.addEventListener('change', event => {
            if (palettes.includes(event.target.value)) { palette = event.target.value; apply(); }
        });
        document.getElementById('ciThemeToggle')?.addEventListener('click', () => { dark = !dark; apply(); });
    });
})();
