(function (root) {
    'use strict';
    function registros(item, itens = []) {
        // Historical bullet lists retain their original category as one record.
        return [item, ...itens.filter(filho => filho.apontamento_origem_id === item.id)]
            .map(registro => ({ id: registro.id || 0, texto: registro.justificativa || '', categoria: registro.categoria || '' }));
    }
    function coletar(card) {
        if (!card || card.querySelector('input[type="radio"]:checked')?.value !== 'nao_conforme') return [];
        return Array.from(card.querySelectorAll('.js-apontamento-extra-item')).map(elemento => ({
            id: Number(elemento.dataset.apontamentoId || 0),
            texto: elemento.querySelector('.js-apontamento-extra').value.trim(),
            categoria: elemento.querySelector('.js-apontamento-categoria').value.trim()
        }));
    }
    const completos = registros => registros.length > 0 && registros.every(a => a.texto.trim() && a.categoria.trim());
    const api = { registros, coletar, completos };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.ChecklistApontamentos = api;
})(typeof window === 'object' ? window : globalThis);
