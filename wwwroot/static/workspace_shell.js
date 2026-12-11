(() => {
    const layout = document.querySelector('.app-layout');
    if (!layout) return;
    const sidebar = document.getElementById('workspaceSidebar');
    const toggle = document.getElementById('sidebarToggle');
    const mobileToggle = document.getElementById('sidebarMobileToggle');
    const overlay = document.getElementById('sidebarOverlay');
    const mobile = window.matchMedia('(max-width: 992px)');
    const groups = [...sidebar.querySelectorAll('[data-sidebar-group]')];
    const save = (key, value) => { try { localStorage.setItem(key, value); } catch { } };
    const read = key => { try { return localStorage.getItem(key); } catch { return null; } };
    let collapsed = read('portal-sidebar-collapsed') === 'true';
    let lastFocus;

    function setCollapsed(value) {
        collapsed = value; save('portal-sidebar-collapsed', String(value));
        layout.classList.toggle('app-layout--sidebar-collapsed', !mobile.matches && value);
        const label = mobile.matches ? 'Fechar menu lateral' : value ? 'Expandir menu lateral' : 'Recolher menu lateral';
        toggle.setAttribute('aria-label', label); toggle.title = label;
        toggle.setAttribute('aria-expanded', String(mobile.matches ? layout.classList.contains('is-menu-open') : !value));
        toggle.querySelector('i').className = `fas fa-${mobile.matches ? 'xmark' : value ? 'chevron-right' : 'chevron-left'}`;
    }
    function setMobile(open) {
        if (open) lastFocus = document.activeElement;
        layout.classList.toggle('is-menu-open', open);
        document.body.classList.toggle('workspace-menu-open', open);
        overlay.hidden = !open;
        mobileToggle.setAttribute('aria-expanded', String(open));
        sidebar.inert = mobile.matches && !open;
        document.querySelector('.main-content').inert = open;
        if (open) { sidebar.setAttribute('role', 'dialog'); sidebar.setAttribute('aria-modal', 'true'); toggle.focus(); }
        else { sidebar.removeAttribute('role'); sidebar.removeAttribute('aria-modal'); }
        setCollapsed(collapsed);
        if (!open && lastFocus?.isConnected) lastFocus.focus();
    }
    for (const group of groups) {
        group.open = !!group.querySelector('a.active');
        group.querySelector('summary').addEventListener('click', event => {
            const opening = !group.open;
            if (!mobile.matches && collapsed) { event.preventDefault(); setCollapsed(false); group.open = true; }
            if (opening || group.open && !collapsed) groups.forEach(other => { if (other !== group) other.open = false; });
        });
    }
    sidebar.querySelectorAll('a.active').forEach(link => link.setAttribute('aria-current', 'page'));
    toggle.addEventListener('click', () => mobile.matches ? setMobile(false) : setCollapsed(!collapsed));
    mobileToggle.addEventListener('click', () => setMobile(true));
    overlay.addEventListener('click', () => setMobile(false));
    document.addEventListener('keydown', event => {
        if (!mobile.matches || !layout.classList.contains('is-menu-open')) return;
        if (event.key === 'Escape') { event.preventDefault(); setMobile(false); }
        if (event.key === 'Tab') {
            const focusable = [...sidebar.querySelectorAll('button, select, summary, a[href]')].filter(el => el.getClientRects().length && !el.disabled);
            if (event.shiftKey && document.activeElement === focusable[0]) { event.preventDefault(); focusable.at(-1).focus(); }
            else if (!event.shiftKey && document.activeElement === focusable.at(-1)) { event.preventDefault(); focusable[0].focus(); }
        }
    });
    mobile.addEventListener('change', () => { setMobile(false); sidebar.inert = mobile.matches; });
    setCollapsed(collapsed); sidebar.inert = mobile.matches;
})();
