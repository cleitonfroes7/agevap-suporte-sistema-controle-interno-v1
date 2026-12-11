const test = require('node:test');
const assert = require('node:assert/strict');
const graphs = require('../wwwroot/static/executivo_graphs.js');
const rows = [
    { id: 1, area: 'A', modalidade: 'Dispensa', situacao: 'Concluído', resultado: 'Com pendências', conformes: 2, naoConformes: 3, categorias: [{ categoria: 'Documento ausente', quantidade: 2 }, { categoria: 'Prazo', quantidade: 1 }] },
    { id: 2, area: 'B', modalidade: 'Dispensa', situacao: 'Concluído', resultado: 'Sem não conformidades', conformes: 4, naoConformes: 0, categorias: [] },
    { id: 3, area: 'A', modalidade: 'Inexigibilidade', situacao: 'Em preenchimento', resultado: 'Em preenchimento', conformes: 1, naoConformes: 1, categorias: [{ categoria: 'Prazo', quantidade: 1 }] },
];

test('Sankey conserva a quantidade de checklists em todas as colunas e ligações', () => {
    const data = graphs.sankeyGraph(rows, ['area', 'modalidade', 'situacao', 'resultado']);
    for (const depth of [0, 1, 2, 3]) assert.equal(data.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 3);
    for (const dim of ['area', 'modalidade', 'situacao']) assert.equal(data.links.filter(l => l.sourceDimension === dim).reduce((s, l) => s + l.value, 0), 3);
    const areaA = data.nodes.find(n => n.dimension === 'area' && n.label === 'A');
    assert.equal(areaA.value, 2);
});

test('Sankey preserva a origem para não inventar caminhos em nós compartilhados', () => {
    const data = graphs.sankeyGraph(rows, ['area', 'modalidade', 'resultado']);
    assert.ok(data.links.some(l => l.origin === 'B' && l.targetLabel === 'Sem não conformidades'));
    assert.ok(!data.links.some(l => l.origin === 'A' && l.targetLabel === 'Sem não conformidades'));
});

test('Rótulos de nós pequenos ficam legíveis dentro do gráfico, sem sobreposição', () => {
    const items = [{ id: 'a', center: 200, height: 40 }, { id: 'b', center: 450, height: 40 }, { id: 'c', center: 475, height: 40 }, { id: 'd', center: 490, height: 40 }];
    const positions = graphs.distributeLabels(items, 50, 510);
    assert.ok(positions.get('a') >= 50);
    assert.ok(positions.get('d') + 40 <= 510);
    for (let i = 1; i < items.length; i++) assert.ok(positions.get(items[i].id) >= positions.get(items[i - 1].id) + 48);
});

test('Cordas por categoria contam quatro itens NC e identificam checklists sem duplicá-los', () => {
    const pairs = graphs.connections(rows, 'area', 'categoria');
    assert.equal(pairs.reduce((s, p) => s + p.value, 0), 4);
    const prazo = pairs.find(p => p.right === 'Prazo');
    assert.equal(prazo.value, 2);
    assert.deepEqual([...prazo.ids], [1, 3]);
    assert.ok(!pairs.some(p => p.left === 'B'));
});

test('Cordas entre área e modalidade contam checklists, uma vez cada', () => {
    const pairs = graphs.connections(rows, 'area', 'modalidade');
    assert.equal(pairs.reduce((s, p) => s + p.value, 0), 3);
    assert.deepEqual(graphs.connections(rows, 'area', 'area'), []);
});

test('As duas metades das cordas representam o mesmo total sem geometria inválida', () => {
    const graph = graphs.chordLayout(graphs.connections(rows, 'area', 'categoria'));
    assert.equal(graph.total, 4);
    for (const side of ['left', 'right']) assert.equal(graph.groups.filter(g => g.side === side).reduce((s, g) => s + g.value, 0), 4);
    for (const ribbon of graph.ribbons) assert.doesNotMatch(ribbon.path, /NaN|Infinity|undefined/);
    assert.equal(graphs.chordLayout([]).total, 0);
});

test('Funil representa grupos exclusivos e os valores reais ao lado', () => {
    const groups = graphs.funnelGroups(rows, 'resultado');
    assert.equal(groups.reduce((s, g) => s + g.count, 0), 3);
    assert.equal(groups[0].label, 'Em preenchimento');
    assert.equal(groups.find(g => g.label === 'Com pendências').avaliados, 5);
    for (const count of [1, 2, 3, 7, 30]) {
        const segments = graphs.funnelSegments(count);
        assert.equal(segments.length, count);
        for (const segment of segments) assert.doesNotMatch(segment.path, /NaN|Infinity|undefined/);
    }
});

test('Sankey de NC conserva itens em cada coluna em vez de contar checklists', () => {
    const measured = graphs.measuredRows(rows, 'nc');
    const graph = graphs.sankeyGraph(measured, ['area', 'modalidade', 'categoria']);
    for (const depth of [0, 1, 2]) assert.equal(graph.nodes.filter(n => n.depth === depth).reduce((sum, n) => sum + n.value, 0), 4);
    assert.equal(graph.nodes.find(n => n.dimension === 'categoria' && n.label === 'Prazo').value, 2);
    assert.equal(new Set(measured.map(r => r.id)).size, 2);
});

test('Cordas entre área e modalidade podem medir erros sem incluir avaliações conformes', () => {
    const pairs = graphs.connections(rows, 'area', 'modalidade', 'nc');
    assert.equal(pairs.reduce((sum, p) => sum + p.value, 0), 4);
    assert.ok(!pairs.some(p => p.ids.has(2)));
});

test('Sankey e cordas de tempo usam dias por fase, sem incluir zero ou duração inválida', () => {
    const checks = [
        { ...rows[0], fases: [{ nome: 'Análise', dias: 10 }, { nome: 'Certame', dias: 20 }, { nome: 'Revisão', dias: 0 }] },
        { ...rows[1], fases: [{ nome: 'Análise', dias: null }, { nome: 'Certame', dias: -1 }] }
    ];
    const measured = graphs.measuredRows(checks, 'dias');
    const sankey = graphs.sankeyGraph(measured, ['area', 'modalidade', 'fase']);
    for (const depth of [0, 1, 2]) assert.equal(sankey.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 30);
    const chord = graphs.chordLayout(graphs.connections(checks, 'area', 'fase', 'dias'));
    assert.equal(chord.total, 30);
    assert.equal(chord.ribbons.length, 2);
    for (const ribbon of chord.ribbons) assert.doesNotMatch(ribbon.motionPath, /NaN|undefined|Infinity/);
});

test('Funil mantém zero dia no tempo médio e mostra NC com a base avaliada', () => {
    const groups = graphs.funnelGroups([{ ...rows[0], tempoDias: 0 }, { ...rows[0], id: 4, tempoDias: 10 }], 'area');
    assert.equal(groups[0].naoConformes, 6);
    assert.equal(groups[0].avaliados, 10);
    assert.deepEqual(groups[0].tempos, [0, 10]);
});

test('Qualidade chega à área com os totais de conformes e NC preservados', () => {
    const measured = graphs.measuredRows(rows, 'qualidade');
    const graph = graphs.sankeyGraph(measured, ['modalidade', 'avaliacao', 'area']);
    for (const depth of [0, 1, 2]) assert.equal(graph.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 11);
    assert.equal(graph.nodes.find(n => n.label === 'Conforme').value, 7);
    assert.equal(graph.nodes.find(n => n.label === 'Não conforme').value, 4);
    assert.equal(graph.nodes.find(n => n.dimension === 'area' && n.label === 'A').value, 7);
});

test('Cordas de qualidade mantêm a mesma base de respostas, sem incluir NA', () => {
    const pairs = graphs.connections(rows, 'area', 'avaliacao', 'qualidade');
    assert.equal(pairs.filter(p => p.right === 'Conforme').reduce((s, p) => s + p.value, 0), 7);
    assert.equal(pairs.filter(p => p.right === 'Não conforme').reduce((s, p) => s + p.value, 0), 4);
});

test('Funil de cobertura tem subconjuntos reais e não confunde ajuste confirmado com resposta conforme', () => {
    const checks = [...rows, { ...rows[1], id: 4, conformes: 0, naoConformes: 0, resultado: 'Somente não se aplica' }];
    const groups = graphs.coverageGroups(checks);
    assert.deepEqual(groups.map(g => g.count), [4, 3, 2, 1]);
    for (let i = 1; i < groups.length; i++) assert.ok([...groups[i].ids].every(id => groups[i - 1].ids.has(id)));
    assert.deepEqual([...groups.at(-1).ids], [2]);
    const segments = graphs.coverageSegments(groups);
    assert.equal(segments.length, 4);
    assert.ok(segments.every(s => s.middleWidth <= 400), 'O funil deve preservar as colunas externas com as quantidades');
    for (const segment of segments) assert.doesNotMatch(segment.path, /NaN|undefined|Infinity/);
    assert.deepEqual(graphs.coverageGroups([]).map(g => g.count), [0, 0, 0, 0]);
});

test('As etiquetas de qualidade incluem NC mesmo quando há muito mais respostas conformes', () => {
    const links = Array.from({ length: 12 }, (_, i) => ({ id: `c-${i}`, value: 1000 - i, right: 'Conforme' }));
    links.push({ id: 'nc', value: 1, right: 'Não conforme' });
    const selected = graphs.selectMotionLinks(links, 'qualidade', 6);
    assert.equal(selected.length, 6);
    assert.ok(selected.includes('nc'));
    assert.ok(selected.some(id => id.startsWith('c-')));
});

test('Normalização de categoria mantém as letras e remove apenas os acentos', () => {
    const fs = require('node:fs'), vm = require('node:vm');
    const source = fs.readFileSync(require.resolve('../wwwroot/static/script_novo_checklist.js'), 'utf8');
    const start = source.indexOf('function normalizarTextoComparacao('), end = source.indexOf('\n    }', start) + 6;
    const normalize = vm.runInNewContext(`(${source.slice(start, end)})`);
    assert.equal(normalize('  Documentação incompleta  '), 'documentacao incompleta');
    assert.equal(normalize('Classificação incorreta'), 'classificacao incorreta');
    assert.equal(normalize('ABC 123'), 'abc 123');
});

test('Leituras sugeridas começam na diretoria e terminam em categoria ou fase', () => {
    for (const preset of Object.values(graphs.sankeyPresets)) assert.equal(preset.dimensions[0], 'diretoriaEntidade');
    assert.equal(graphs.sankeyPresets.qualidade.dimensions.length, 6);
    assert.equal(graphs.sankeyPresets.qualidade.dimensions.at(-1), 'categoria');
    assert.equal(graphs.sankeyPresets.nc.dimensions.length, 5);
    assert.equal(graphs.sankeyPresets.nc.dimensions.at(-1), 'categoria');
    assert.equal(graphs.sankeyPresets.dias.dimensions.length, 5);
    assert.equal(graphs.sankeyPresets.dias.dimensions.at(-1), 'fase');
});

test('Quantidade de níveis varia de dois a seis mantendo o destino e sem dimensões repetidas', () => {
    for (const measure of ['qualidade', 'nc', 'dias', 'checklists']) {
        const preset = graphs.sankeyPresets[measure === 'checklists' ? 'responsabilidade' : measure];
        for (const size of [2, 3, 4, 5, 6]) {
            const dimensions = graphs.normalizeSankeyDimensions(preset.dimensions, measure, size);
            assert.equal(dimensions.length, Math.min(size, graphs.availableSankeyDimensions(measure).length));
            assert.equal(new Set(dimensions).size, dimensions.length);
            assert.equal(dimensions.at(-1), preset.dimensions.at(-1));
        }
    }
    assert.deepEqual(graphs.normalizeSankeyDimensions(['fase', 'area', 'area', 'inexistente'], 'qualidade', 2), ['diretoriaEntidade', 'area']);
});

test('Seletores evitam atribuir categorias a fases sem vínculo no cadastro', () => {
    assert.ok(!graphs.availableSankeyDimensions('dias').includes('categoria'));
    assert.ok(!graphs.availableSankeyDimensions('nc').includes('fase'));
    assert.ok(!graphs.availableSankeyDimensions('checklists').includes('categoria'));
    assert.ok(graphs.availableSankeyDimensions('qualidade').includes('avaliacao'));
});

test('Seis níveis de qualidade conservam a base e categorias recebem apenas os itens NC correspondentes', () => {
    const measured = graphs.measuredRows(rows, 'qualidade');
    const graph = graphs.sankeyGraph(measured, graphs.sankeyPresets.qualidade.dimensions);
    for (let depth = 0; depth < 6; depth++) assert.equal(graph.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 11);
    const categories = graph.nodes.filter(n => n.dimension === 'categoria');
    assert.equal(categories.find(n => n.label === 'Conforme — sem categoria de NC').value, 7);
    assert.equal(categories.filter(n => n.label !== 'Conforme — sem categoria de NC').reduce((s, n) => s + n.value, 0), 4);
    assert.equal(categories.find(n => n.label === 'Documento ausente').value, 2);
});

test('Confirmação de ajustes aparece separada sem transformar NC em conforme', () => {
    const data = graphs.measuredRows([{ ...rows[0], ajustesConfirmados: true }], 'qualidade');
    assert.equal(data.filter(r => r.avaliacao === 'Não conforme').reduce((s, r) => s + r.peso, 0), 3);
    assert.ok(data.filter(r => r.avaliacao === 'Não conforme').every(r => r.tratativa === 'Ajustes confirmados'));
    assert.equal(data.find(r => r.avaliacao === 'Conforme').tratativa, 'Sem NC para tratar');
    assert.ok(graphs.measuredRows([rows[0]], 'nc').every(r => r.tratativa === 'Sem confirmação de ajustes'));
});

test('Seleção em caminhos longos preserva as colunas anteriores mesmo quando o primeiro nível coincide', () => {
    const checks = [{ ...rows[0], situacao: 'Concluído' }, { ...rows[1], situacao: 'Concluído' }];
    const dimensions = ['situacao', 'area', 'modalidade', 'resultado'];
    const graph = graphs.sankeyGraph(checks, dimensions);
    const links = graph.links.filter(l => l.sourceDimension === 'modalidade');
    assert.equal(links.length, 2);
    for (const link of links) {
        const matches = checks.filter(row => graphs.matchesSankeyLink(row, link));
        assert.equal(matches.length, 1);
        assert.equal(matches[0].resultado, link.targetLabel);
        assert.equal(matches[0].area, link.prefix.find(([dimension]) => dimension === 'area')[1]);
    }
});

test('Qualidade em dois níveis mantém separados os valores conformes e NC em uma mesma ligação', () => {
    const measured = graphs.measuredRows(rows, 'qualidade');
    const graph = graphs.sankeyGraph(measured, ['modalidade', 'area']);
    const links = graph.links.filter(l => l.sourceLabel === 'Dispensa' && l.targetLabel === 'A');
    assert.equal(links.length, 2);
    for (const link of links) {
        const matches = measured.filter(row => graphs.matchesSankeyLink(row, link));
        assert.ok(matches.every(row => row.avaliacao === link.assessment));
        assert.equal(matches.reduce((s, r) => s + r.peso, 0), link.value);
    }
});

test('Leituras padrão salvas recebem a hierarquia nova e configurações personalizadas são preservadas', () => {
    const old = { measure: 'dias', dimensions: ['modalidade', 'situacao', 'area', 'fase'] };
    assert.deepEqual(graphs.restoreSankeyConfiguration(old).dimensions, graphs.sankeyPresets.dias.dimensions);
    const custom = { measure: 'dias', dimensions: ['area', 'fase'] };
    assert.deepEqual(graphs.restoreSankeyConfiguration(custom), custom);
    assert.deepEqual(graphs.restoreSankeyConfiguration({ ...old, version: 3 }).dimensions, old.dimensions);
    assert.equal(graphs.restoreSankeyConfiguration({ measure: 'errado', dimensions: [] }), null);
});

test('Diretoria, entidade e área direta não multiplicam os itens ou inventam gerências', () => {
    const checks = [{ ...rows[0], diretoria: 'DIPLAE', entidade: 'Entidade não identificada', diretoriaEntidade: 'DIPLAE', area: 'DIPLAE', areaDiretaNaDiretoria: true }];
    const measured = graphs.measuredRows(checks, 'qualidade');
    const graph = graphs.sankeyGraph(measured, ['diretoria', 'entidade', 'area', 'avaliacao', 'categoria']);
    for (let depth = 0; depth < 5; depth++) assert.equal(graph.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 5);
    assert.equal(graph.nodes.find(n => n.dimension === 'area').label, 'DIPLAE');
    assert.equal(graph.nodes.find(n => n.dimension === 'diretoria').label, 'DIPLAE');
});

test('Filtro de categoria restringe os itens do fluxo, mantendo a base original intacta', () => {
    const measured = graphs.measuredRows(rows, 'qualidade');
    const filtered = graphs.filterSankeyRows(measured, { categoria: ['Prazo'] });
    assert.equal(filtered.reduce((s, r) => s + r.peso, 0), 2);
    assert.deepEqual([...new Set(filtered.map(r => r.id))], [1, 3]);
    assert.ok(filtered.every(r => r.avaliacao === 'Não conforme'));
    assert.equal(rows[0].naoConformes, 3);
    assert.equal(rows[0].categorias.length, 2);
    assert.equal(measured.reduce((s, r) => s + r.peso, 0), 11);
});

test('Filtros aceitam vários valores de um campo e combinam campos diferentes', () => {
    const measured = graphs.measuredRows(rows, 'nc');
    const filtered = graphs.filterSankeyRows(measured, { categoria: ['Prazo', 'Documento ausente'], modalidade: ['Dispensa'], area: ['A'] });
    assert.equal(filtered.reduce((s, r) => s + r.peso, 0), 3);
    assert.ok(filtered.every(r => r.id === 1));
    assert.deepEqual(graphs.filterSankeyRows(measured, { categoria: ['Prazo'], area: ['B'] }), []);
});

test('Filtro de fase usa o valor exato e não mistura nomes semelhantes ou categorias', () => {
    const measured = graphs.measuredRows([{ ...rows[0], fases: [{ nome: 'Fase 1', dias: 10 }, { nome: 'Fase 10', dias: 25 }, { nome: 'Zero', dias: 0 }] }], 'dias');
    const filtered = graphs.filterSankeyRows(measured, { fase: ['Fase 1'] });
    assert.equal(filtered.reduce((s, r) => s + r.peso, 0), 10);
    assert.equal(filtered.length, 1);
    assert.deepEqual(graphs.filterSankeyRows(measured, { fase: ['Zero'] }), []);
    assert.ok(!graphs.sankeyFilterFields('dias').includes('categoria'));
    assert.ok(!graphs.sankeyFilterFields('nc').includes('fase'));
});

test('Filtrar vários contratos do mesmo checklist não duplica a quantidade', () => {
    const measured = graphs.measuredRows([{ ...rows[0], contratos: ['ANA_036_25', 'INEA_069_22'] }, { ...rows[1], contratos: [] }], 'checklists');
    assert.equal(graphs.filterSankeyRows(measured, { contrato: ['ANA_036_25', 'INEA_069_22'] }).length, 1);
    assert.equal(graphs.filterSankeyRows(measured, { contrato: ['__SEM_CONTRATO__'] })[0].id, 2);
    assert.equal(graphs.filterSankeyRows(measured, { contrato: ['INEA_069_22_TRANSP'] }).length, 0);
});

test('Opções do campo consideram outros filtros e preservam seleções fora do recorte', () => {
    const measured = graphs.measuredRows(rows, 'nc');
    const options = graphs.sankeyFilterOptions(measured, 'categoria', { categoria: ['Prazo', 'Categoria antiga'], modalidade: ['Dispensa'] });
    assert.deepEqual(options.filter(o => o.available).map(o => o.value), ['Documento ausente', 'Prazo']);
    assert.deepEqual(options.find(o => o.value === 'Categoria antiga'), { value: 'Categoria antiga', available: false });
    assert.deepEqual(graphs.sankeyFilterOptions([], 'fase'), []);
});

test('Busca na lista aceita acentos, códigos e texto parcial sem mudar os valores selecionados', () => {
    assert.ok(graphs.matchesFilterSearch('Análise Jurídica do certame', 'analise juridica'));
    assert.ok(graphs.matchesFilterSearch('INEA 069/22', '069/22'));
    assert.ok(graphs.matchesFilterSearch('Diretoria de Planejamento e Ações Estratégicas', 'acoes'));
    assert.ok(!graphs.matchesFilterSearch('Fase de abertura', 'juridica'));
});

test('Filtros guardados aceitam apenas campos compatíveis e valores de lista válidos', () => {
    const saved = { categoria: [' Prazo ', 'Prazo', '', 5], fase: ['Análise'], segredo: ['x'], area: 'A' };
    assert.deepEqual(graphs.normalizeSankeyFilters(saved, 'nc'), { categoria: ['Prazo'] });
    assert.deepEqual(graphs.normalizeSankeyFilters(saved, 'dias'), { fase: ['Análise'] });
    assert.deepEqual(graphs.normalizeSankeyFilters(null, 'nc'), {});
    assert.deepEqual(graphs.normalizeSankeyFilters([], 'nc'), {});
});

test('Quantidades continuam conservadas após filtros em campos fora dos níveis escolhidos', () => {
    const filtered = graphs.filterSankeyRows(graphs.measuredRows(rows, 'qualidade'), { categoria: ['Prazo'], situacao: ['Concluído'] });
    const graph = graphs.sankeyGraph(filtered, ['modalidade', 'area']);
    for (const depth of [0, 1]) assert.equal(graph.nodes.filter(n => n.depth === depth).reduce((s, n) => s + n.value, 0), 1);
});

test('Realce da seleção usa os mesmos filtros do fluxo e não excede os valores desenhados', () => {
    const measured = graphs.measuredRows(rows, 'qualidade'), filters = { categoria: ['Prazo'] };
    const dimensions = graphs.sankeyPresets.qualidade.dimensions;
    const graph = graphs.sankeyGraph(graphs.filterSankeyRows(measured, filters), dimensions);
    const selected = graphs.sankeyGraph(graphs.filterSankeyRows(measured.filter(r => r.id === 1), filters), dimensions);
    const baseLinks = new Map(graph.links.map(l => [l.id, l.value]));
    for (const link of selected.links) assert.ok(link.value <= baseLinks.get(link.id));
});
