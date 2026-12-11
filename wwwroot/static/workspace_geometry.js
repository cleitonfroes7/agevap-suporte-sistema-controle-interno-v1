/* Convert viewport coordinates to CSS coordinates when the workspace is compact. */
((root, factory) => {
    const api = factory();
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.CIViewport = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, () => {
    const scale = (element = typeof document === 'undefined' ? null : document.documentElement) => {
        let factor = 1;
        for (let node = element; node; node = node.parentElement) factor *= parseFloat(getComputedStyle(node).zoom) || 1;
        return factor;
    };
    const unscale = (value, factor = scale()) => value / (Number.isFinite(factor) && factor > 0 ? factor : 1);
    const rect = (element, factor = scale(element)) => {
        const bounds = element.getBoundingClientRect();
        return Object.fromEntries(['x', 'y', 'left', 'right', 'top', 'bottom', 'width', 'height'].map(key => [key, unscale(bounds[key], factor)]));
    };
    return { scale, unscale, rect, width: () => unscale(window.innerWidth), height: () => unscale(window.innerHeight) };
});
