const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const metrics = require('../wwwroot/static/ci_dashboard_metrics.js');
const source = fs.readFileSync(require.resolve('../Views/Dashboard/DASHBOARD-CONF.cshtml'), 'utf8');
const scripts = [...source.matchAll(/<script>([\s\S]*?)<\/script>/g)].map(m => m[1]);

test('Séries pequenas usam os meses e valores recebidos, incluindo zero válido', () => {
    assert.deepEqual(metrics.monthly([{ mes: '2026-02', total: 0 }, { mes: '2026-01', total: 4 }, { mes: '', total: 99 }], 'total'),
        { months: ['2026-01', '2026-02'], values: [4, 0] });
});
test('Teia mantém cinco indicadores gerais e pondera a taxa pela base avaliada', () => {
    const data = metrics.radar({ total_avaliados: 100, conformes: 10, nao_conformes: 90 },
        [{ mes: '2026-01', avaliados: 10 }, { mes: '2026-02', avaliados: 90 }]);
    assert.equal(data.labels.length, 5);
    assert.equal(data.values[0], 10);
    assert.equal(data.values[1], 10);
    assert.ok(Math.abs(data.values[2] - 10) < 1e-10);
    assert.ok(Math.abs(data.values[3] - 100 * 50 / 90) < 1e-10);
    assert.equal(data.values[4], 10);
    assert.deepEqual(data.reference, [98, 98, 98, 100, 98]);
    assert.equal(metrics.radar({ total_avaliados: 0, conformes: 0, nao_conformes: 0 }, []), null);
    assert.equal(metrics.radar({ total_avaliados: 1, conformes: 1, nao_conformes: 0 }, []).values[3], null);
});
test('Donut conserva todas as NC mesmo com categorias fora das cinco primeiras', () => {
    const data = [{ categoria: 'A', total_nao_conformidades: 6 }, { categoria: 'B', total_nao_conformidades: 2 }];
    assert.deepEqual(metrics.categories(data, 10, 1), { labels: ['A', 'Demais categorias'], values: [6, 4], total: 10 });
    assert.equal(metrics.categories(data, 5), null);
});
test('Distribuição completa identifica inclusive categorias pequenas sem agrupamento', () => {
    const rows = Array.from({ length: 15 }, (_, i) => ({ categoria: 'Categoria ' + i, total_nao_conformidades: i + 1 }));
    const data = metrics.categories(rows, 120);
    assert.equal(data.labels.length, 15);
    assert.ok(data.labels.includes('Categoria 0'));
    assert.ok(!data.labels.includes('Demais categorias'));
    assert.equal(data.values.reduce((a, b) => a + b, 0), 120);
    assert.equal(metrics.categories(rows.slice(0, 5), 120), null, 'Dados parciais não podem ocultar categorias sem identificação');
});
test('Incidência distingue checklists, confirmações e itens sem estimar eficácia', () => {
    assert.deepEqual(metrics.incidence({ checklists_avaliados: 7, checklists_com_nc: 4, checklists_com_confirmacao: 1 }),
        { base: 7, withNc: 4, withoutNc: 3, confirmed: 1, pending: 3, confirmationPercent: 25 });
    assert.equal(metrics.incidence({ checklists_avaliados: 1, checklists_com_nc: 2, checklists_com_confirmacao: 1 }), null);
    assert.equal(metrics.incidence({ checklists_avaliados: 0, checklists_com_nc: 0, checklists_com_confirmacao: 0 }).confirmationPercent, null);
});

function app({ failFilters = false, noLibrary = false, deferredOld } = {}) {
    const handlers = [], charts = [], elements = new Map();
    function node(id) {
        return { id, value: '', textContent: '', innerHTML: '', hidden: id === 'bloco-diagnostico-acoes',
            classList: { add() {}, toggle() {} }, attributes: {}, children: [], style: {},
            addEventListener() {}, setAttribute(k, v) { this.attributes[k] = v; }, getAttribute(k) { return this.attributes[k]; },
            querySelectorAll() { return []; }, appendChild(child) { this.children.push(child); },
            append(...children) { this.children.push(...children); }, replaceChildren(...children) { this.children = [...children]; },
            closest() { return elements.get(['topCategoriasChart', 'naoConformidadesCategoriaChart', 'recorrenciaNcChart'].includes(id) ? 'bloco-diagnostico-acoes' : 'bloco-resumo-executivo'); }
        };
    }
    for (const id of [...source.matchAll(/id="([^"]+)"/g)].map(m => m[1])) elements.set(id, node(id));
    elements.set('tbody', node('tbody'));
    const panels = ['bloco-resumo-executivo', 'bloco-diagnostico-acoes'].map(id => elements.get(id));
    const tabs = panels.map(panel => { const tab = node('tab-' + panel.id); tab.attributes['data-dashboard-tab'] = panel.id; return tab; });
    panels.forEach(panel => panel.attributes['data-dashboard-panel'] = panel.id);
    const document = {
        addEventListener(name, callback) { if (name === 'DOMContentLoaded') handlers.push(callback); },
        getElementById: id => elements.get(id) || null,
        querySelector: selector => selector.includes('tbody') ? elements.get('tbody') : elements.get(selector.slice(1)) || null,
        querySelectorAll(selector) {
            if (selector === '[data-dashboard-tab]') return tabs;
            if (selector === '[data-dashboard-panel]') return panels;
            return [...elements.values()].filter(e => (e.__apexChartOptions || e.__apexChartInstance) && !e.closest().hidden);
        },
        createElement: tag => node(tag)
    };
    const context = vm.createContext({ document, URLSearchParams, Event, CIDashboardMetrics: metrics,
        console: { error() {} }, location: { search: '', pathname: '/DASHBOARD-CONF' }, history: { replaceState() {} },
        localStorage: { getItem() { return null; }, setItem() {} }, requestAnimationFrame: fn => fn(), dispatchEvent() {},
        fetch: async url => {
            const parsed = new URL(url, 'https://test.invalid'), current = parsed.searchParams.get('modalidade') === 'Dispensa';
            if (deferredOld && !current && parsed.pathname !== '/api/dashboard/filtros') await deferredOld;
            const nc = current ? 2 : 6;
            const data = {
                '/api/dashboard/filtros': { areas: ['Área A'], modalidades: ['Dispensa'] },
                '/api/checklist-por-mes': [{ mes: '2026-01', total: current ? 2 : 7 }],
                '/api/evolucao-conformidade': [{ mes: '2026-01', conformes: 10 - nc, nao_conformes: nc, avaliados: 10, taxa_conformidade: 100 - nc * 10 }],
                '/api/nao-conformidades-por-modalidade': [{ modalidade: 'Dispensa', nao_conformes: nc, total_avaliados: 10 }],
                '/api/taxa-conformidade': { taxa: 100 - nc * 10, total_avaliados: 10, conformes: 10 - nc, nao_conformes: nc,
                    checklists_avaliados: 7, checklists_com_nc: 4, checklists_com_confirmacao: 1 },
                '/api/top-categorias-nao-conformidades': [{ categoria: 'Documento', total_nao_conformidades: nc, percentual_total_nc: 100, total_nc_recorte: nc }]
            }[parsed.pathname];
            return { ok: !(failFilters && parsed.pathname === '/api/dashboard/filtros'), json: async () => data };
        }
    });
    context.window = context;
    if (!noLibrary) context.ApexCharts = class {
        constructor(target, options) { this.target = target; this.options = options; this.calls = 0; charts.push(this); }
        render() { this.calls++; if (this.calls > 1) throw new Error('Render duplicado'); return Promise.resolve(); }
        destroy() {}
    };
    scripts.forEach(script => vm.runInContext(script, context));
    return { context, charts, elements, panels, start: () => Promise.all(handlers.map(fn => fn())) };
}

test('Falha nas opções dos filtros não impede os indicadores e os 11 gráficos', async () => {
    const page = app({ failFilters: true }); await page.start();
    assert.equal(page.elements.get('totalChecklists').textContent, 7);
    assert.equal(page.charts.length, 8, 'Resumo: quatro gráficos e quatro gráficos pequenos');
    page.context.renderTopCategoriasChart([{ categoria: 'Principal', total_nao_conformidades: 3, percentual_total_nc: 60 }]);
    page.panels[0].hidden = true; page.panels[1].hidden = false;
    page.context.renderVisibleConfCharts();
    assert.equal(page.charts.length, 11, 'Os três gráficos da outra aba são desenhados após a abertura');
    assert.ok(page.charts.every(c => c.calls === 1));
    const pareto = page.charts.find(c => c.target.id === 'topCategoriasChart');
    assert.equal(pareto.options.series[1].data[0], 60, 'O top selecionado não pode virar artificialmente 100%');
    const radar = page.charts.find(c => c.target.id === 'conformidadeRadarChart');
    assert.equal(radar.options.chart.type, 'radar');
    assert.equal(radar.options.labels.length, 5);
    assert.equal(page.elements.get('confCategoryLegend').children.length, 1);
    assert.equal(page.charts.find(c => c.target.id === 'naoConformidadesCategoriaChart').options.dataLabels.enabled, false);
});

test('Ausência da biblioteca não transforma dados válidos em zero', async () => {
    const page = app({ noLibrary: true }); await page.start();
    assert.equal(page.elements.get('totalChecklists').textContent, 7);
    assert.equal(page.elements.get('totalNaoConformidades').textContent, 6);
    assert.match(page.elements.get('naoConformidadesPieChart').textContent, /biblioteca/);
});

test('Gráfico vazio não recupera a série anterior ao reabrir uma aba', async () => {
    const page = app(); await page.start();
    assert.ok(page.elements.get('topCategoriasChart').__apexChartOptions);
    page.context.renderTopCategoriasChart([]);
    assert.equal(page.elements.get('topCategoriasChart').__apexChartOptions, null);
    page.panels[0].hidden = true; page.panels[1].hidden = false;
    page.context.renderVisibleConfCharts();
    assert.ok(!page.charts.some(c => c.target.id === 'topCategoriasChart'));
});

test('Respostas de um filtro anterior não sobrescrevem o recorte atual', async () => {
    let release; const gate = new Promise(resolve => release = resolve);
    const page = app({ deferredOld: gate }), firstLoad = page.start();
    await new Promise(resolve => setImmediate(resolve));
    await vm.runInContext("confFilters.modalidade = 'Dispensa'; recarregarDashboardConf();", page.context);
    assert.equal(page.elements.get('totalChecklists').textContent, 2);
    release(); await firstLoad;
    assert.equal(page.elements.get('totalNaoConformidades').textContent, 2);
    assert.equal(page.elements.get('totalChecklists').textContent, 2);
    assert.ok(page.charts.filter(c => c.target.id === 'naoConformidadesPieChart').every(c => c.options.series[0].data[0] === 2));
});
