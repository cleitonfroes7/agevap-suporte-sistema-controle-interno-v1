(function (root) {
    'use strict';
    const validarSigad = valor => /^[0-9]{5}\.[0-9]{6}\/[0-9]{4}$/.test(valor);
    function formatarSigad(valor) {
        const digitos = String(valor || '').replace(/\D/g, '').slice(0, 15);
        return digitos.slice(0, 5) + (digitos.length > 5 ? '.' + digitos.slice(5, 11) : '')
            + (digitos.length > 11 ? '/' + digitos.slice(11) : '');
    }
    const api = { validarSigad, formatarSigad };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.ProcessoCampos = api;
})(typeof window === 'object' ? window : globalThis);
