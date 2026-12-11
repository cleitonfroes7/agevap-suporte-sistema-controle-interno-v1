(function (root, factory) {
    const api = factory();
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.CIDashboardMetrics = api;
})(typeof window !== 'undefined' ? window : globalThis, function () {
    function monthly(rows, field) {
        const sorted = (rows || []).filter(r => /^\d{4}-\d{2}$/.test(r.mes) && Number.isFinite(r[field]) && r[field] >= 0)
            .slice().sort((a, b) => a.mes.localeCompare(b.mes));
        return { months: sorted.map(r => r.mes), values: sorted.map(r => r[field]) };
    }
    function radar(data, months) {
        if (!data || !(data.total_avaliados > 0) || !Number.isFinite(data.conformes) || !Number.isFinite(data.nao_conformes)) return null;
        const rate = 100 * data.conformes / data.total_avaliados;
        const monthlyValues = monthly(months, 'avaliados').values;
        const peak = Math.max(...monthlyValues, 0);
        const coverage = peak > 0 ? 100 * monthlyValues.reduce((sum, v) => sum + v, 0) / monthlyValues.length / peak : null;
        return {
            labels: ['Taxa real', 'Conformes', 'Controle de NC', 'Cobertura mensal', 'Resultado global'],
            values: [rate, rate, 100 * (1 - data.nao_conformes / data.total_avaliados), coverage, rate],
            reference: [98, 98, 98, 100, 98]
        };
    }
    function categories(rows, total, limit = Infinity) {
        if (!Number.isFinite(total) || total < 0) return null;
        const top = (rows || []).filter(r => Number.isFinite(r.total_nao_conformidades) && r.total_nao_conformidades > 0)
            .slice().sort((a, b) => b.total_nao_conformidades - a.total_nao_conformidades).slice(0, limit);
        const values = top.map(r => r.total_nao_conformidades), labels = top.map(r => r.categoria);
        const rest = total - values.reduce((sum, v) => sum + v, 0);
        if (rest < 0) return null;
        if (rest && !Number.isFinite(limit)) return null;
        if (rest) { labels.push('Demais categorias'); values.push(rest); }
        return { labels, values, total };
    }
    function incidence(data) {
        if (!data) return null;
        const base = data.checklists_avaliados, withNc = data.checklists_com_nc, confirmed = data.checklists_com_confirmacao;
        if (![base, withNc, confirmed].every(Number.isInteger) || confirmed < 0 || withNc < confirmed || base < withNc) return null;
        return { base, withNc, withoutNc: base - withNc, confirmed, pending: withNc - confirmed,
            confirmationPercent: withNc ? 100 * confirmed / withNc : null };
    }
    return { monthly, radar, categories, incidence };
});
