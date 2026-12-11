(() => {
    const root = document.getElementById('executiveDashboard');
    if (!root) return;
    const graph = window.CIExecutiveGraphs;
    const ns = 'http://www.w3.org/2000/svg';
    const $ = id => document.getElementById(id);
    const number = value => new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 }).format(value);
    const percent = (part, total) => total ? `${number(100 * part / total)}%` : '—';
    const labels = { ...graph.sankeyDimensions, resultado: 'Resultado', incidencia: 'Incidência de NC' };
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const state = { rows: [], analysis: null, view: 'sankey', selection: null, paused: reducedMotion.matches, zoom: { sankey: 1, chord: 1, funnel: 1 }, sequence: 0, controller: null };
    state.sankey = { measure: 'qualidade', dimensions: [...graph.sankeyPresets.qualidade.dimensions] };
    state.sankeyFilters = { qualidade: {}, nc: {}, dias: {}, checklists: {} };
    state.contractLabels = new Map();
    const filterLabels = { ...labels, contrato: 'Contrato de gestão', resultado: 'Resultado do checklist', incidencia: 'Incidência de NC' };
    const hoverTip = document.createElement('div');
    hoverTip.className = 'exec-tooltip'; hoverTip.hidden = true; hoverTip.setAttribute('role', 'tooltip'); root.append(hoverTip);
    const days = value => value === null || value === undefined ? '—' : `${number(value)} d`;
    const typeLabel = value => ({ 'gestor-unico': 'Gestor — Único', 'ato-convocatorio': 'Ato convocatório', 'agegoias-consulta': 'AGEGOIÁS — Consulta', 'pedido-cot-dispensa': 'Pedido cot./dispensa', 'inexigibilidade': 'Inexigibilidade' }[value.replace(/-p[123]$/, '')] || value.replace(/-/g, ' ')) + (/-p[123]$/.test(value) ? ` — ${value.slice(-2).toUpperCase()}` : '');
    const rate = value => value === null || value === undefined ? '—' : `${number(value)}%`;
    const unit = measure => measure === 'nc' ? 'itens NC' : measure === 'dias' ? 'dias de fase' : measure === 'qualidade' ? 'itens avaliados' : 'checklists';
    function motion(svg, path, fill, index, value, measure, assessment, direction = '→') {
        if (reducedMotion.matches) return;
        const label = `${number(value)} ${measure === 'qualidade' ? assessment === 'Conforme' ? 'conformes' : 'NC' : measure === 'dias' ? 'd' : measure === 'nc' ? 'NC' : 'checklists'} ${direction}`;
        const tag = element('g', { class: 'exec-flow-quantity', 'pointer-events': 'none', 'aria-hidden': 'true' }, svg);
        const width = Math.max(64, label.length * 6.5 + 18);
        element('rect', { x: -width / 2, y: -12, width, height: 24, rx: 5, fill: 'var(--surface)', stroke: fill, 'stroke-width': 1.2 }, tag);
        text(tag, 0, 4, label, 'exec-flow-value', { 'text-anchor': 'middle' });
        const duration = `${13 + index % 4}s`, begin = `-${(index * 2) % 11}s`;
        element('animateMotion', { path, dur: duration, begin, repeatCount: 'indefinite', keyPoints: '.12;.88', keyTimes: '0;1', calcMode: 'linear' }, tag);
        element('animate', { attributeName: 'opacity', values: '0;1;1;0', keyTimes: '0;.08;.9;1', dur: duration, begin, repeatCount: 'indefinite' }, tag);
    }
    function applyMotion() {
        root.dataset.motionPaused = String(state.paused || reducedMotion.matches);
        for (const svg of root.querySelectorAll('.executive__drawing svg')) {
            if (state.paused || reducedMotion.matches) svg.pauseAnimations?.();
            else svg.unpauseAnimations?.();
        }
        const button = $('execMotion');
        button.setAttribute('aria-pressed', String(state.paused));
        button.disabled = reducedMotion.matches;
        button.textContent = reducedMotion.matches ? 'Movimento reduzido' : state.paused ? '▶ Retomar animações' : 'Ⅱ Pausar animações';
        button.title = reducedMotion.matches ? 'A preferência de movimento reduzido do sistema está ativa.' : 'Pausar ou retomar o fluxo dos três diagramas';
    }

    function element(tag, attributes = {}, parent, text) {
        const node = document.createElementNS(ns, tag);
        for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, value);
        if (text !== undefined) node.textContent = text;
        if (parent) parent.append(node);
        return node;
    }
    const text = (parent, x, y, value, cls = 'exec-chart-label', attributes = {}) => element('text', { x, y, class: cls, ...attributes }, parent, value);
    const tooltip = (node, value) => element('title', {}, node, value);
    function wrap(parent, x, y, value, width = 28, attributes = {}) {
        const words = String(value).split(/\s+/), lines = [];
        let line = '';
        for (const word of words) {
            if (`${line} ${word}`.trim().length > width && line) { lines.push(line); line = word; }
            else line = `${line} ${word}`.trim();
        }
        if (line) lines.push(line);
        const node = text(parent, x, y, '', 'exec-chart-label', attributes);
        lines.slice(0, 2).forEach((value, i) => element('tspan', { x, dy: i ? 13 : 0 }, node,
            i === 1 && lines.length > 2 ? value.slice(0, width - 1) + '…' : value));
        return Math.min(lines.length, 2);
    }
    function color(key) {
        if (key === 'Conforme' || key === 'Conforme — sem categoria de NC' || key === 'Sem NC para tratar') return 'var(--mint)';
        if (key === 'Não conforme') return 'var(--destructive)';
        let hash = 0;
        for (const char of String(key)) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
        return `var(--chord-${hash % 9 + 1})`;
    }
    function interactive(node, label, callback, active = false) {
        node.setAttribute('role', 'button');
        node.setAttribute('tabindex', '0');
        node.setAttribute('aria-label', label);
        node.setAttribute('aria-pressed', String(active));
        node.addEventListener('click', callback);
        const showTip = event => {
            hoverTip.textContent = label; hoverTip.hidden = false;
            const box = CIViewport.rect(node);
            hoverTip.style.left = `${Math.max(8, Math.min(CIViewport.width() - 330, (event.clientX ? CIViewport.unscale(event.clientX) : box.x) + 15))}px`;
            hoverTip.style.top = `${Math.max(8, Math.min(CIViewport.height() - 110, (event.clientY ? CIViewport.unscale(event.clientY) : box.y) + 15))}px`;
        };
        node.addEventListener('pointerenter', showTip);
        node.addEventListener('pointermove', showTip);
        node.addEventListener('focus', showTip);
        node.addEventListener('pointerleave', () => { hoverTip.hidden = true; });
        node.addEventListener('blur', () => { hoverTip.hidden = true; });
        node.addEventListener('keydown', event => {
            if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); callback(); }
        });
    }
    function canvas(type, width, height) {
        const target = $(`${type}Chart`);
        target.replaceChildren();
        return element('svg', { viewBox: `0 0 ${width} ${height}`, role: 'group', 'aria-label': type === 'sankey' ? 'Fluxo das análises entre dimensões' : type === 'chord' ? 'Conexões entre as dimensões selecionadas' : 'Distribuição do andamento dos checklists' }, target);
    }
    function empty(type, message = 'Nenhum checklist encontrado. Ajuste os filtros para explorar outro recorte.') {
        const p = document.createElement('p');
        p.className = 'exec-chart-empty';
        p.textContent = message;
        $(`${type}Chart`).replaceChildren(p);
    }
    function choose(rows, label, key) {
        state.selection = state.selection?.key === key ? null : { rows, label, key, ids: new Set(rows.map(row => row.id)) };
        draw();
        renderDetails();
    }

    const currentSankeyFilters = () => state.sankeyFilters[state.sankey.measure];
    const measureSankeyRows = entries => graph.measuredRows(entries.map(row => ({ ...row, tipo: typeLabel(row.tipo || 'Tipo não informado') })), state.sankey.measure);
    const filterValueLabel = (field, value) => field === 'contrato' ? value === '__SEM_CONTRATO__' ? 'Contrato não informado' : state.contractLabels.get(value) || value : value;
    function closeSankeyFilterPicker(restoreFocus = false) {
        $('sankeyFilterPopup').hidden = true;
        $('sankeyFilterValue').setAttribute('aria-expanded', 'false');
        if (restoreFocus) $('sankeyFilterValue').focus();
    }
    function renderSankeyFilterOptions() {
        const target = $('sankeyFilterOptions'), field = $('sankeyFilterField').value, filters = currentSankeyFilters();
        const focusedValue = document.activeElement?.dataset?.filterValue;
        const options = graph.sankeyFilterOptions(measureSankeyRows(state.rows), field, filters)
            .map(option => ({ ...option, label: filterValueLabel(field, option.value) }))
            .filter(option => graph.matchesFilterSearch(option.label, $('sankeyFilterSearch').value))
            .sort((a, b) => a.label.localeCompare(b.label, 'pt-BR', { numeric: true }));
        target.replaceChildren();
        for (const [index, option] of options.entries()) {
            const button = document.createElement('button'); button.type = 'button'; button.role = 'option'; button.tabIndex = index ? -1 : 0;
            button.dataset.filterValue = option.value;
            const selected = (filters[field] || []).includes(option.value);
            button.setAttribute('aria-selected', String(selected));
            const mark = document.createElement('span'); mark.className = 'sankey-filter-check'; mark.setAttribute('aria-hidden', 'true'); mark.textContent = selected ? '✓' : '';
            const copy = document.createElement('span'); copy.textContent = option.label;
            if (!option.available) { const note = document.createElement('small'); note.textContent = 'Fora do recorte atual'; copy.append(note); }
            button.append(mark, copy);
            button.addEventListener('click', () => {
                const values = new Set(currentSankeyFilters()[field] || []);
                if (values.has(option.value)) values.delete(option.value); else values.add(option.value);
                if (values.size) currentSankeyFilters()[field] = [...values]; else delete currentSankeyFilters()[field];
                updateSankeyFilters();
            });
            target.append(button);
        }
        $('sankeyFilterSearchStatus').textContent = options.length ? `${options.length} opção(ões) · seleção múltipla` : 'Nenhum valor encontrado para esta busca e recorte.';
        if (focusedValue !== undefined && !$('sankeyFilterPopup').hidden)
            [...target.children].find(button => button.dataset.filterValue === focusedValue)?.focus();
    }
    function refreshSankeyFilters() {
        const fieldSelect = $('sankeyFilterField'), previous = fieldSelect.value;
        fieldSelect.replaceChildren();
        for (const field of graph.sankeyFilterFields(state.sankey.measure)) fieldSelect.append(new Option(filterLabels[field], field));
        fieldSelect.value = [...fieldSelect.options].some(option => option.value === previous) ? previous : state.sankey.measure === 'dias' ? 'fase' : state.sankey.measure === 'checklists' ? 'area' : 'categoria';
        const filters = currentSankeyFilters(), entries = Object.entries(filters), valuesCount = entries.reduce((sum, [, values]) => sum + values.length, 0);
        if (!state.sankeyFilterPanelInitialized) {
            $('sankeyFiltersPanel').open = entries.length > 0;
            state.sankeyFilterPanelInitialized = true;
        }
        $('sankeyFilterCount').textContent = entries.length ? `${entries.length} campo(s) · ${valuesCount} valor(es) selecionado(s)` : 'Sem filtros adicionais';
        const selected = filters[fieldSelect.value]?.length || 0;
        $('sankeyFilterValueText').textContent = selected ? `${selected} valor(es) selecionado(s)` : 'Todos os valores · selecionar';
        $('sankeyFilterValue').disabled = state.filtersLoading || !state.rows.length;
        $('sankeyFilterClearField').disabled = !selected;
        $('sankeyFilterReset').disabled = !entries.length;
        $('sankeyFilterChips').replaceChildren();
        for (const [field, values] of entries) for (const value of values) {
            const button = document.createElement('button'); button.type = 'button'; button.className = 'sankey-filter-chip';
            const label = `${filterLabels[field]}: ${filterValueLabel(field, value)}`;
            button.title = label; button.setAttribute('aria-label', `Remover filtro ${label}`);
            const text = document.createElement('span'); text.textContent = label;
            const icon = document.createElement('span'); icon.textContent = '×'; icon.setAttribute('aria-hidden', 'true');
            button.append(text, icon);
            button.addEventListener('click', () => {
                currentSankeyFilters()[field] = currentSankeyFilters()[field].filter(entry => entry !== value);
                if (!currentSankeyFilters()[field].length) delete currentSankeyFilters()[field];
                updateSankeyFilters(); $('sankeyFilterValue').focus();
            });
            $('sankeyFilterChips').append(button);
        }
        renderSankeyFilterOptions();
    }
    function updateSankeyFilters() {
        state.selection = null;
        try { localStorage.setItem('ci-executive-sankey-filters-v1', JSON.stringify(state.sankeyFilters)); } catch { }
        refreshSankeyFilters(); draw(); renderDetails();
    }

    function refreshSankeyControls() {
        const { measure, dimensions } = state.sankey;
        $('sankeyMeasure').value = measure;
        $('sankeyDepth').value = String(dimensions.length);
        for (const option of $('sankeyDepth').options) option.disabled = Number(option.value) > graph.availableSankeyDimensions(measure).length;
        const preset = Object.entries(graph.sankeyPresets).find(([, value]) => value.measure === measure && JSON.stringify(value.dimensions) === JSON.stringify(dimensions));
        $('sankeyPreset').value = preset?.[0] || 'personalizado';
        $('sankeyLevels').replaceChildren();
        dimensions.forEach((dimension, index) => {
            const label = document.createElement('label'); label.className = 'exec-control';
            label.textContent = `Nível ${index + 1}${index === dimensions.length - 1 ? ' · destino' : ''}`;
            const select = document.createElement('select'); select.id = `sankeyLevel${index + 1}`;
            for (const key of graph.availableSankeyDimensions(measure)) select.append(new Option(labels[key], key));
            select.value = dimension;
            select.addEventListener('change', () => {
                const previous = state.sankey.dimensions[index], other = state.sankey.dimensions.indexOf(select.value);
                if (other >= 0 && other !== index) state.sankey.dimensions[other] = previous;
                state.sankey.dimensions[index] = select.value;
                updateSankey(); $(`sankeyLevel${index + 1}`).focus();
            });
            label.append(select); $('sankeyLevels').append(label);
        });
        $('sankeyScope').textContent = measure === 'dias'
            ? 'Dias registrados por fase. As fases podem se sobrepor. Categorias de NC ficam nas medidas de itens, pois não há vínculo de cada apontamento com uma fase.'
            : measure === 'qualidade' ? 'Conformes seguem sem categoria de NC. Ajustes confirmados são uma confirmação do checklist; os itens originalmente não conformes continuam como NC.'
            : measure === 'nc' ? 'Cada item NC conta uma vez por coluna. A confirmação de ajustes do checklist não altera a categoria nem reclassifica o item como conforme.'
            : 'Cada checklist conta uma vez por coluna. Para detalhar categorias ou fases, selecione a medida de itens ou de dias.';
        $('sankeyHierarchyNote').hidden = !dimensions.some(key => ['diretoriaEntidade', 'diretoria', 'entidade'].includes(key));
    }
    function updateSankey() {
        state.selection = null;
        closeSankeyFilterPicker();
        refreshSankeyControls();
        refreshSankeyFilters();
        try { localStorage.setItem('ci-executive-sankey-v2', JSON.stringify({ ...state.sankey, version: 3 })); } catch { }
        draw(); renderDetails();
    }

    function drawSankey() {
        const { measure, dimensions } = state.sankey;
        const filters = currentSankeyFilters(), allRows = measureSankeyRows(state.rows), rows = graph.filterSankeyRows(allRows, filters);
        const total = rows.reduce((sum, row) => sum + row.peso, 0), checks = new Set(rows.map(row => row.id)).size;
        const filtered = Object.keys(filters).length > 0;
        $('sankeyFilterScope').textContent = `${filtered ? `Fluxo filtrado: ${number(total)} ${unit(measure)} em ${number(checks)} checklists.` : 'Os filtros do Sankey refinam somente este fluxo.'} Indicadores e demais visualizações seguem os filtros principais.`;
        $('sankeyUnit').textContent = measure === 'dias' ? 'Largura = soma dos dias de fase · fases podem se sobrepor · não é o tempo total do processo' : `Largura proporcional a ${unit(measure)} · ${number(total)} no recorte`;
        $('sankeyDescription').textContent = dimensions.map(dimension => labels[dimension]).join(' → ');
        if (!state.rows.length) return empty('sankey');
        if (filtered && !rows.length) return empty('sankey', 'Nenhum fluxo corresponde aos filtros do Sankey. Remova um valor ou limpe os filtros.');
        if (!window.d3?.sankey) return empty('sankey', 'Não foi possível carregar o diagrama. Atualize a página para tentar novamente.');
        if (!total) return empty('sankey', measure === 'nc' ? 'Nenhum item não conforme neste recorte.' : measure === 'dias' ? 'Não há duração positiva válida por fase neste recorte. Fases de zero dia aparecem na tabela de tempos.' : 'Nenhum item avaliado neste recorte.');
        const definition = graph.sankeyGraph(rows, dimensions);
        const maxNodes = Math.max(...dimensions.map((_, depth) => definition.nodes.filter(node => node.depth === depth).length));
        const width = Math.max(1200, (dimensions.length - 1) * 330 + 170), height = Math.max(400, maxNodes * 55 + 85);
        const layout = d3.sankey().nodeId(node => node.id).nodeWidth(10).nodePadding(25)
            .nodeAlign(d3.sankeyJustify).iterations(32).extent([[25, 60], [width - 25, height - 30]])(definition);
        const svg = canvas('sankey', width, height);
        state.sankeyWidth = width;
        $('sankeyChart').style.minWidth = `${width * state.zoom.sankey}px`;
        $('sankeyChart').style.maxWidth = 'none';
        const selectedRows = state.selection ? graph.filterSankeyRows(state.selection.flowRows || measureSankeyRows(state.selection.rows), filters) : null;
        const selected = selectedRows ? graph.sankeyGraph(selectedRows, dimensions) : null;
        const selectedLinks = new Map(selected?.links.map(link => [link.id, link.value]) || []);
        const selectedNodes = new Map(selected?.nodes.map(node => [node.id, node.value]) || []);
        const animated = new Set(graph.selectMotionLinks(layout.links.filter(l => !state.selection || selectedLinks.get(l.id)), measure));
        dimensions.forEach((dimension, i) => {
            const node = layout.nodes.find(node => node.depth === i);
            text(svg, i === dimensions.length - 1 ? node.x1 : node.x0, 30, `${labels[dimension].toUpperCase()} · ${layout.nodes.filter(n => n.depth === i).length}`, 'exec-chart-heading', { 'text-anchor': i === dimensions.length - 1 ? 'end' : 'start' });
        });
        for (const [index, link] of layout.links.entries()) {
            const path = d3.sankeyLinkHorizontal()(link);
            const activeValue = state.selection ? selectedLinks.get(link.id) || 0 : link.value;
            const assessment = link.assessment;
            const flowColor = color(assessment || link.origin);
            const ribbon = element('path', { d: path, fill: 'none', stroke: flowColor, 'stroke-width': link.width, opacity: state.selection ? .09 : .28, class: 'exec-ribbon' }, svg);
            const flowUnit = measure === 'qualidade' ? assessment === 'Conforme' ? 'itens conformes' : 'itens NC' : unit(measure);
            const description = `${link.prefix.map(([, label]) => label).join(' → ')}: ${number(link.value)} ${flowUnit}`;
            tooltip(ribbon, description);
            const matching = rows.filter(row => graph.matchesSankeyLink(row, link));
            const ids = new Set(matching.map(row => row.id)), key = 'sankey-link-' + link.id;
            interactive(ribbon, description, () => {
                state.selection = state.selection?.key === key ? null : { rows: state.rows.filter(row => ids.has(row.id)), label: description, key, ids, flowRows: matching };
                draw(); renderDetails();
            }, state.selection?.key === key);
            if (state.selection && activeValue) element('path', { d: path, fill: 'none', stroke: flowColor, 'stroke-width': link.width * activeValue / link.value, opacity: .74, 'pointer-events': 'none' }, svg);
            if (animated.has(link.id) && activeValue) motion(svg, path, flowColor, index, activeValue, measure, assessment);
        }
        const labelPositions = new Map();
        for (let depth = 0; depth < dimensions.length; depth++) {
            const nodes = layout.nodes.filter(node => node.depth === depth);
            const positions = graph.distributeLabels(nodes.map(node => ({ id: node.id, center: (node.y0 + node.y1) / 2,
                height: node.label.length > (dimensions.length > 3 ? 24 : 34) ? 43 : 30 })), 60, height - 23);
            for (const [id, position] of positions) labelPositions.set(id, position);
        }
        for (const node of layout.nodes) {
            const key = 'sankey-node-' + node.id;
            const group = element('g', { class: 'exec-node' }, svg);
            const value = state.selection ? selectedNodes.get(node.id) || 0 : node.value;
            const fill = measure === 'qualidade' && node.dimension === 'area' ? 'var(--graphite)' : color(node.label);
            element('rect', { x: node.x0, y: node.y0, width: node.x1 - node.x0, height: Math.max(.5, node.y1 - node.y0), rx: 1, fill, opacity: state.selection ? .22 : .72 }, group);
            if (state.selection && value) element('rect', { x: node.x0, y: node.y0, width: node.x1 - node.x0, height: (node.y1 - node.y0) * value / node.value, rx: 1, fill }, group);
            const last = node.depth === dimensions.length - 1, x = last ? node.x0 - 9 : node.x1 + 9;
            const top = labelPositions.get(node.id) + 11;
            const center = (node.y0 + node.y1) / 2;
            if (Math.abs(top - center) > 12) element('path', { d: `M${last ? node.x0 : node.x1},${center}L${x},${top - 3}`, stroke: 'var(--connector)', 'stroke-width': .7, fill: 'none' }, group);
            const lines = wrap(group, x, top, node.label, dimensions.length > 3 ? 24 : 34, { 'text-anchor': last ? 'end' : 'start' });
            text(group, x, top + lines * 13 + 3, state.selection ? `${number(value)} de ${number(node.value)}` : `${number(node.value)} ${unit(measure)}`, 'exec-chart-small', { 'text-anchor': last ? 'end' : 'start' });
            tooltip(group, `${node.label}: ${number(node.value)} ${unit(measure)} (${percent(node.value, total)})`);
            interactive(group, `${node.label}: ${number(node.value)} ${unit(measure)}. Selecionar grupo.`, () => {
                const matching = rows.filter(row => row[node.dimension] === node.label), ids = new Set(matching.map(row => row.id));
                state.selection = state.selection?.key === key ? null : { rows: state.rows.filter(row => ids.has(row.id)), label: node.label, key, ids, flowRows: matching };
                draw(); renderDetails();
            }, state.selection?.key === key);
        }
    }

    function drawChord() {
        const left = $('chordLeft').value, right = $('chordRight').value, measure = $('chordMeasure').value;
        const pairs = graph.connections(state.rows, left, right, measure);
        const isCategory = measure === 'nc';
        $('chordUnit').textContent = measure === 'dias' ? 'Medida: soma dos dias de fase · pode haver sobreposição entre fases' : isCategory ? 'Medida: itens não conformes · a confirmação de ajustes não exclui os itens NC registrados' : 'Medida: checklists · cada checklist participa de uma conexão';
        if (!pairs.length) return empty('chord', isCategory && state.rows.length ? 'Nenhum item não conforme neste recorte. Escolha “Conformes e NC” na medida para consultar as respostas avaliadas.' : undefined);
        const layout = graph.chordLayout(pairs);
        const maxGroups = Math.max(...['left', 'right'].map(side => layout.groups.filter(g => g.side === side).length));
        const height = Math.max(560, maxGroups * 43 + 90), cx = 600, cy = height / 2 + 12;
        const svg = canvas('chord', 1200, height);
        const circle = element('g', { transform: `translate(${cx},${cy})` }, svg);
        text(svg, 24, 30, labels[left].toUpperCase(), 'exec-chart-heading');
        text(svg, 1176, 30, labels[right].toUpperCase(), 'exec-chart-heading', { 'text-anchor': 'end' });
        text(svg, 600, 30, `${number(layout.total)} ${unit(measure).toUpperCase()}`, 'exec-chart-heading', { 'text-anchor': 'middle' });
        const selectedPairs = new Map(state.selection ? graph.connections(state.selection.rows, left, right, measure).map(pair => [pair.id, pair.value]) : []);
        // When a category is selected, only its actual pair contributions are highlighted.
        const selectedKey = state.selection?.key;
        const categorySelection = selectedKey?.startsWith('chord-') ? state.selection.pairIds : null;
        const animated = new Set(graph.selectMotionLinks(layout.ribbons.filter(r => !state.selection || (categorySelection ? categorySelection.has(r.id) : selectedPairs.has(r.id))), measure, 6));
        for (const [index, ribbon] of layout.ribbons.entries()) {
            const key = 'chord-pair-' + ribbon.id;
            const active = !state.selection || (categorySelection ? categorySelection.has(ribbon.id) : selectedPairs.has(ribbon.id));
            const flowColor = color(measure === 'qualidade' ? ribbon.right : ribbon.left);
            const path = element('path', { d: ribbon.path, fill: flowColor, opacity: state.selection ? active ? .64 : .05 : .28, class: 'exec-ribbon', stroke: 'var(--surface)', 'stroke-width': .4 }, circle);
            const description = `${ribbon.left} ↔ ${ribbon.right}: ${number(ribbon.value)} ${unit(measure)}`;
            tooltip(path, description);
            const rows = state.rows.filter(row => ribbon.ids.has(row.id));
            interactive(path, description, () => {
                const clear = state.selection?.key === key;
                state.selection = clear ? null : { rows, label: `${ribbon.left} ↔ ${ribbon.right}`, key, ids: ribbon.ids, pairIds: new Set([ribbon.id]) };
                draw(); renderDetails();
            }, selectedKey === key);
            if (animated.has(ribbon.id) && active) motion(circle, ribbon.motionPath, flowColor, index, state.selection && !categorySelection ? selectedPairs.get(ribbon.id) : ribbon.value, measure, ribbon.right);
        }
        const positions = new Map();
        for (const side of ['left', 'right']) {
            const groups = layout.groups.filter(group => group.side === side).sort((a, b) => Math.sin((a.start + a.end) / 2) - Math.sin((b.start + b.end) / 2));
            groups.forEach((group, i) => positions.set(group.id, groups.length === 1 ? cy : cy - (groups.length - 1) * 43 / 2 + i * 43));
        }
        for (const group of layout.groups) {
            const x = group.side === 'left' ? 20 : 940, y = positions.get(group.id);
            const angle = (group.start + group.end) / 2;
            const ax = cx + 222 * Math.cos(angle), ay = cy + 222 * Math.sin(angle);
            const gx = group.side === 'left' ? x + 240 : x;
            element('path', { d: `M${ax},${ay}L${(ax + gx) / 2},${y}H${gx}`, fill: 'none', stroke: 'var(--connector)', 'stroke-width': .7, opacity: .7 }, svg);
            const node = element('g', { class: 'exec-node' }, svg);
            element('path', { d: graph.groupPath(group), transform: `translate(${cx},${cy})`, fill: 'none', stroke: group.side === 'left' ? color(group.label) : 'var(--graphite)', 'stroke-width': 12 }, node);
            element('rect', { x, y: y - 18, width: 240, height: 36, rx: 4, fill: 'var(--surface)', stroke: 'var(--border)' }, node);
            element('rect', { x: x + 8, y: y - 11, width: 2, height: 22, fill: group.side === 'left' ? color(group.label) : 'var(--graphite)' }, node);
            text(node, x + 18, y - 3, group.label.length > 33 ? group.label.slice(0, 32) + '…' : group.label);
            text(node, x + 18, y + 11, `${number(group.value)} · ${percent(group.value, layout.total)} do recorte`, 'exec-chart-small');
            tooltip(node, `${group.label}: ${number(group.value)} ${unit(measure)}`);
            const matching = pairs.filter(pair => pair[group.side] === group.label);
            const ids = new Set(matching.flatMap(pair => [...pair.ids]));
            const rows = state.rows.filter(row => ids.has(row.id));
            const key = 'chord-group-' + group.id;
            interactive(node, `${group.label}: ${number(group.value)}. Selecionar conexões.`, () => {
                state.selection = state.selection?.key === key ? null : { rows, label: group.label, key, ids, pairIds: new Set(matching.map(pair => pair.id)) };
                draw(); renderDetails();
            }, selectedKey === key);
        }
    }

    function drawFunnel() {
        const dimension = $('funnelDimension').value;
        const coverage = dimension === 'cobertura';
        const groups = coverage ? graph.coverageGroups(state.rows) : graph.funnelGroups(state.rows, dimension);
        if (!state.rows.length) return empty('funnel');
        const segments = coverage ? graph.coverageSegments(groups) : graph.funnelSegments(groups.length);
        $('funnelUnit').textContent = coverage ? 'Largura proporcional aos checklists · subconjuntos da mesma base, sem inferir datas de transição' : 'Distribuição exclusiva · formato ilustrativo · leia as quantidades e participações';
        $('funnelDescription').textContent = coverage ? 'Do total de checklists aos concluídos sem NC: cada faixa é um subconjunto da anterior. Confirmação de ajuste não equivale a nova avaliação conforme.' : 'Compare o resultado registrado. Cada checklist aparece em um grupo.';
        const svg = canvas('funnel', 1100, segments[0].height);
        text(svg, 235, 30, 'CHECKLISTS', 'exec-chart-heading', { 'text-anchor': 'end' });
        text(svg, 855, 30, 'PARTICIPAÇÃO NO RECORTE', 'exec-chart-heading');
        groups.forEach((group, index) => {
            const segment = segments[index], key = 'funnel-' + dimension + group.label;
            const item = element('g', { class: 'exec-node' }, svg);
            const statusColor = group.label === 'Com pendências' ? 'var(--ember)' : group.label === 'Ajustes confirmados' ? 'var(--mint)' : ['Sem avaliação', 'Situação não informada', 'Somente não se aplica'].includes(group.label) ? 'var(--graphite)' : 'var(--signal)';
            const fill = coverage ? ['var(--signal-deep)', 'var(--signal)', 'var(--mint)', 'var(--mint)'][index] : dimension === 'resultado' ? statusColor : color(group.label);
            const active = !state.selection || [...group.ids].some(id => state.selection.ids.has(id));
            element('path', { d: segment.path, fill, opacity: active ? .94 : .2, stroke: 'var(--surface-raised)', 'stroke-width': 2 }, item);
            if (group.count > 0 && active) motion(svg, `M550,${segment.middle + 12}V${segment.middle + 36}`, fill, index, group.count, 'checklists', undefined, '↓');
            const left = 550 - segment.middleWidth / 2, right = 550 + segment.middleWidth / 2;
            element('path', { d: `M250,${segment.middle}H${left}M${right},${segment.middle}H830`, fill: 'none', stroke: fill, 'stroke-width': 1, 'stroke-dasharray': '3 5', opacity: .5 }, item);
            text(item, 235, segment.middle - 2, number(group.count), 'exec-chart-label', { 'text-anchor': 'end', style: 'font-family:var(--font-mono);font-size:20px;font-weight:500' });
            text(item, 235, segment.middle + 15, group.count === 1 ? 'checklist' : 'checklists', 'exec-chart-small', { 'text-anchor': 'end' });
            text(item, 855, segment.middle - 2, percent(group.count, state.rows.length), 'exec-chart-label', { style: 'font-family:var(--font-mono);font-size:20px;font-weight:500' });
            text(item, 855, segment.middle + 15, `${number(group.naoConformes)} itens NC · taxa ${percent(group.naoConformes, group.avaliados)}`, 'exec-chart-small');
            text(item, 855, segment.middle + 29, `Tempo médio: ${days(group.tempos.length ? group.tempos.reduce((a, b) => a + b, 0) / group.tempos.length : null)}`, 'exec-chart-small');
            const inside = segment.middleWidth > 190;
            wrap(item, inside ? 550 : Math.max(650, right + 20), segment.middle - 22, group.label, inside ? 24 : 25,
                { 'text-anchor': inside ? 'middle' : 'start', style: inside ? 'fill:var(--control-on-fg);font-weight:600' : 'font-weight:500' });
            tooltip(item, `${group.label}: ${number(group.count)} checklists, ${percent(group.count, state.rows.length)} do recorte, ${number(group.avaliados)} itens avaliados.`);
            interactive(item, `${group.label}: ${number(group.count)} checklists. Selecionar faixa.`, () => choose(state.rows.filter(row => group.ids.has(row.id)), group.label, key), state.selection?.key === key);
        });
    }

    function draw() {
        hoverTip.hidden = true;
        if (state.view === 'sankey') drawSankey();
        else if (state.view === 'chord') drawChord();
        else drawFunnel();
        applyMotion();
    }
    function renderDetails() {
        const selection = state.selection;
        $('execDetails').hidden = !selection;
        $('execSelectionRows').replaceChildren();
        if (!selection) return;
        $('execSelectionTitle').textContent = selection.label;
        const processCount = new Set(selection.rows.map(row => row.processoId)).size;
        $('execSelectionMeta').textContent = `${number(selection.rows.length)} checklists · ${number(processCount)} processos${selection.rows.length > 100 ? ' · exibindo os primeiros 100 registros' : ''}`;
        for (const row of selection.rows.slice(0, 100)) {
            const tr = document.createElement('tr');
            const process = tr.insertCell();
            const label = `${row.numeroProcesso || 'Processo sem número'}`;
            if (root.dataset.canOpen === 'true') {
                const link = document.createElement('a');
                link.href = `/detalhes-checklist/${row.id}`;
                link.textContent = label;
                process.append(link);
            } else process.textContent = label;
            const detail = document.createElement('small');
            detail.textContent = `Checklist #${row.id}`;
            process.append(detail);
            [row.area, row.modalidade, row.resultado, number(row.naoConformes), days(row.tempoDias)].forEach(value => { tr.insertCell().textContent = value; });
            $('execSelectionRows').append(tr);
        }
    }
    function renderSummary(summary) {
        const analysis = state.analysis;
        $('kpiChecklists').textContent = number(summary.checklists);
        $('kpiChecklistsMeta').textContent = `${number(summary.processos)} processos · ${number(analysis.checklistsComNc)} com NC · ${number(summary.concluidos)} concluídos`;
        $('kpiCompliance').textContent = rate(summary.taxaConformidade);
        $('kpiComplianceMeta').textContent = `${number(summary.conformes)} conformes / ${number(summary.itensAvaliados)} avaliados`;
        $('kpiNc').textContent = number(summary.naoConformidades);
        $('kpiNcMeta').textContent = `${rate(analysis.taxaNc)} dos itens avaliados · ${number(summary.comPendencias)} checklists sem confirmação de ajustes`;
        $('kpiCoverage').textContent = percent(summary.totalItens - summary.semResposta, summary.totalItens);
        $('kpiCoverageMeta').textContent = `${number(summary.totalItens - summary.semResposta)} / ${number(summary.totalItens)} respostas · ${number(summary.naoSeAplica)} não se aplica`;
        $('kpiTime').textContent = days(analysis.medianaDias);
        $('kpiTimeMeta').textContent = `Média: ${days(analysis.tempoMedioDias)} · ${number(analysis.checklistsComTempo)} checklists com datas`;
        $('kpiP90').textContent = days(analysis.p90Dias);
        $('kpiMedianMeta').textContent = 'Janela registrada · não soma fases sobrepostas';
        const area = analysis.areas.find(a => a.grupo !== 'Área não informada' && a.itensNc > 0);
        const modality = analysis.modalidades.find(m => m.itensNc > 0);
        const phase = analysis.fases[0];
        const insights = [
            ['Área com mais apontamentos', area ? `${area.grupo}: ${number(area.itensNc)} itens NC em ${number(area.itensAvaliados)} avaliados (${rate(area.taxaNc)}). Compare a taxa antes de concluir sobre desempenho.` : 'Sem não conformidades atribuídas a uma área identificada.'],
            ['Modalidade com mais apontamentos', modality ? `${modality.grupo}: ${number(modality.itensNc)} itens NC, taxa de ${rate(modality.taxaNc)} e ${number(modality.checklists)} checklists na base.` : 'Nenhuma não conformidade registrada neste recorte.'],
            ['Fase com maior P90', phase ? `${phase.fase}: P90 de ${days(phase.p90Dias)}, mediana de ${days(phase.medianaDias)}, em ${number(phase.medicoes)} medições.` : 'Sem duração válida por fase neste recorte.']
        ];
        $('execInsights').replaceChildren();
        for (const [title, body] of insights) {
            const article = document.createElement('article'), strong = document.createElement('strong'), p = document.createElement('p');
            strong.textContent = title; p.textContent = body; article.append(strong, p); $('execInsights').append(article);
        }
        $('execCoverage').textContent = `Cobertura do recorte · ${number(summary.semArea)} checklists sem área · ${number(summary.semContrato)} sem contrato · ${number(analysis.checklistsComTempo)} de ${number(summary.checklists)} com janela de tempo válida${summary.semData ? ` · ${number(summary.semData)} sem data de criação` : ''}.`;
        $('execCoverageDetail').textContent = `${number(analysis.semJanelaValida)} checklists sem janela de tempo válida; ${number(analysis.fasesSemDuracao)} marcos sem duração válida. ${number(analysis.checklistsComDuracaoSemDatas)} checklists possuem duração de fase informada sem par de datas válido. Os gráficos de dias omitem fases de zero dia; elas permanecem nas estatísticas da tabela.`;
        renderComparisons();
    }

    function tableRows(id, rows, values, columns, selectable = true) {
        const target = $(id);
        target.replaceChildren();
        if (!rows.length) {
            const tr = document.createElement('tr'), td = tr.insertCell();
            td.colSpan = columns; td.textContent = 'Sem registros válidos neste recorte.'; target.append(tr); return;
        }
        for (const row of rows) {
            const tr = document.createElement('tr');
            values(row).forEach((value, index) => {
                const td = tr.insertCell();
                if (!index && selectable) {
                    const button = document.createElement('button');
                    button.type = 'button'; button.className = 'exec-table-link'; button.textContent = value;
                    button.addEventListener('click', () => {
                        const ids = new Set(row.ids);
                        choose(state.rows.filter(r => ids.has(r.id)), value, `${id}-${value}`);
                        $('execDetails').scrollIntoView({ behavior: reducedMotion.matches ? 'instant' : 'smooth', block: 'nearest' });
                    });
                    td.append(button);
                } else td.textContent = value;
                if (index) td.className = 'exec-number';
            });
            target.append(tr);
        }
    }
    function renderComparisons() {
        if (!state.analysis) return;
        const metric = $('execOrder').value;
        const rows = [...state.analysis[$('execCompare').value]].sort((a, b) => (b[metric] ?? -1) - (a[metric] ?? -1) || b.itensAvaliados - a.itensAvaliados);
        $('execComparisonNote').textContent = $('execCompare').value === 'contratos'
            ? 'Um checklist pode atender a vários contratos. As linhas contam vínculos; não some seus totais. A taxa de cada contrato usa seus próprios itens avaliados.'
            : 'Compare taxas junto da base avaliada e do tipo de checklist. Use “Somente concluídos” para excluir avaliações em preenchimento; grupos pequenos não definem as melhores áreas.';
        tableRows('execComparisonRows', rows, r => [$('execCompare').value === 'tipos' ? typeLabel(r.grupo) : r.grupo, `${number(r.checklistsComNc)} / ${number(r.checklists)}`, `${number(r.itensConformes)} / ${number(r.itensAvaliados)}`, number(r.itensNc), rate(r.taxaConformidade), rate(r.taxaNc), days(r.medianaDias), `${days(r.p90Dias)} / ${number(r.comTempo)}`], 8);
        tableRows('execCategoryRows', state.analysis.categorias, r => [r.categoria, number(r.itensNc), rate(r.participacao), rate(r.acumulado), number(r.checklists), number(r.processos)], 6);
        tableRows('execPhaseRows', state.analysis.fases, r => [r.fase, days(r.mediaDias), days(r.medianaDias), days(r.p90Dias), number(r.medicoes)], 5);
        tableRows('execNcTimeRows', state.analysis.comparacaoNc, r => [r.grupo, number(r.checklists), days(r.mediaDias), days(r.p90Dias), number(r.comTempo)], 5);
    }

    async function loadData() {
        const sequence = ++state.sequence;
        state.filtersLoading = true;
        closeSankeyFilterPicker(); refreshSankeyFilters();
        state.controller?.abort();
        state.controller = new AbortController();
        const query = new URLSearchParams();
        for (const [key, id] of [['area', 'execArea'], ['modalidade', 'execModality'], ['contrato', 'execContract'], ['situacao', 'execStatus'], ['inicio', 'execStart'], ['fim', 'execEnd']]) if ($(id).value) query.set(key, $(id).value);
        $('execMessage').hidden = false;
        $('execMessage').dataset.error = 'false';
        $('execMessage').textContent = 'Atualizando o recorte…';
        $('execKpis').setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(`/api/dashboard/executivo?${query}`, { cache: 'no-store', signal: state.controller.signal });
            if (!response.ok) {
                const body = await response.json().catch(() => ({}));
                throw new Error(response.status === 401 ? 'Sua sessão expirou. Entre novamente para consultar os dados.' : body.message || 'Não foi possível carregar os dados. Tente novamente.');
            }
            const data = await response.json();
            if (sequence !== state.sequence) return;
            syncContracts(data.contratosDisponiveis || []);
            state.contractLabels = new Map((data.contratosDisponiveis || []).map(contract => [contract.codigo, contract.rotulo]));
            state.rows = data.registros;
            state.analysis = data.analises;
            state.selection = null;
            renderSummary(data.resumo);
            renderDetails();
            draw();
            $('execMessage').hidden = true;
            const inicio = $('execStart').value, fim = $('execEnd').value;
            const format = value => new Date(`${value}T12:00:00`).toLocaleDateString('pt-BR');
            $('execPeriod').textContent = `${inicio ? `A partir de ${format(inicio)}` : 'Desde o primeiro registro'}${fim ? ` até ${format(fim)}` : ' · sem limite final'} · datas de criação dos checklists`;
            $('execUpdated').textContent = `Atualizado às ${new Date().toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}`;
        } catch (error) {
            if (sequence !== state.sequence || error.name === 'AbortError') return;
            state.rows = []; state.selection = null; state.analysis = null;
            $('execMessage').hidden = false;
            $('execMessage').dataset.error = 'true';
            $('execMessage').textContent = error.message;
            for (const id of ['kpiChecklists', 'kpiNc', 'kpiCompliance', 'kpiCoverage', 'kpiTime', 'kpiP90']) $(id).textContent = '—';
            for (const id of ['kpiChecklistsMeta', 'kpiNcMeta', 'kpiComplianceMeta', 'kpiCoverageMeta', 'kpiTimeMeta', 'kpiMedianMeta']) $(id).textContent = 'Dados indisponíveis';
            $('execUpdated').textContent = 'Atualização indisponível';
            $('execInsights').replaceChildren();
            $('execCoverage').textContent = '';
            $('execCoverageDetail').textContent = '';
            for (const id of ['execComparisonRows', 'execCategoryRows', 'execPhaseRows', 'execNcTimeRows']) $(id).replaceChildren();
            renderDetails();
            for (const type of ['sankey', 'chord', 'funnel']) empty(type, 'Dados indisponíveis. Revise os filtros e tente novamente.');
            $('sankeyFilterScope').textContent = 'Dados indisponíveis. Tente atualizar os filtros principais.';
            $('sankeyUnit').textContent = 'Dados indisponíveis';
        } finally {
            if (sequence === state.sequence) {
                $('execKpis').setAttribute('aria-busy', 'false');
                state.filtersLoading = false; refreshSankeyFilters();
            }
        }
    }
    async function loadOptions() {
        try {
            const response = await fetch('/api/dashboard/filtros', { cache: 'no-store' });
            if (!response.ok) return;
            const data = await response.json();
            for (const [id, values] of [['execArea', data.areas], ['execModality', data.modalidades]]) {
                for (const value of values || []) {
                    const option = document.createElement('option'); option.value = value; option.textContent = value; $(id).append(option);
                }
            }
        } catch { /* Filters remain usable by period when an options request fails. */ }
    }
    function syncContracts(contracts) {
        const select = $('execContract'), selected = select.value, selectedLabel = select.selectedOptions[0]?.textContent;
        select.replaceChildren(new Option('Todos os contratos', ''), new Option('Contrato não informado', '__SEM_CONTRATO__'));
        for (const contract of contracts) select.append(new Option(contract.rotulo, contract.codigo));
        if (selected && ![...select.options].some(o => o.value === selected)) select.append(new Option(selectedLabel, selected));
        select.value = selected;
    }
    function switchView(view) {
        state.view = view;
        state.selection = null;
        for (const tab of root.querySelectorAll('[data-view]')) {
            const active = tab.dataset.view === view;
            tab.setAttribute('aria-selected', String(active)); tab.tabIndex = active ? 0 : -1;
            $(`panel-${tab.dataset.view}`).hidden = !active;
        }
        draw(); renderDetails();
    }
    for (const tab of root.querySelectorAll('[data-view]')) {
        tab.addEventListener('click', () => switchView(tab.dataset.view));
        tab.addEventListener('keydown', event => {
            const tabs = [...root.querySelectorAll('[data-view]')], index = tabs.indexOf(tab);
            const next = event.key === 'ArrowRight' ? (index + 1) % tabs.length : event.key === 'ArrowLeft' ? (index + tabs.length - 1) % tabs.length : event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : -1;
            if (next < 0) return;
            event.preventDefault(); switchView(tabs[next].dataset.view); tabs[next].focus();
        });
    }
    $('execFilters').addEventListener('submit', event => { event.preventDefault(); loadData(); });
    $('execReset').addEventListener('click', () => { $('execFilters').reset(); loadData(); });
    function openSankeyFilterPicker(focusOption = false) {
        if ($('sankeyFilterValue').disabled) return;
        $('sankeyFilterSearch').value = '';
        $('sankeyFilterPopup').hidden = false;
        $('sankeyFilterValue').setAttribute('aria-expanded', 'true');
        renderSankeyFilterOptions();
        const bounds = CIViewport.rect($('sankeyFilterPicker')), below = CIViewport.height() - bounds.bottom;
        $('sankeyFilterPopup').classList.toggle('is-above', below < $('sankeyFilterPopup').offsetHeight + 12 && bounds.top > below);
        if (focusOption && $('sankeyFilterOptions').firstElementChild) $('sankeyFilterOptions').firstElementChild.focus();
        else $('sankeyFilterSearch').focus();
    }
    $('sankeyFilterValue').addEventListener('click', () => $('sankeyFilterPopup').hidden ? openSankeyFilterPicker() : closeSankeyFilterPicker());
    $('sankeyFilterValue').addEventListener('keydown', event => {
        if (event.key === 'ArrowDown') { event.preventDefault(); openSankeyFilterPicker(true); }
    });
    $('sankeyFilterField').addEventListener('change', () => {
        closeSankeyFilterPicker(); $('sankeyFilterSearch').value = ''; refreshSankeyFilters();
    });
    $('sankeyFilterSearch').addEventListener('input', renderSankeyFilterOptions);
    $('sankeyFilterSearch').addEventListener('keydown', event => {
        if (event.key === 'ArrowDown' && $('sankeyFilterOptions').firstElementChild) { event.preventDefault(); $('sankeyFilterOptions').firstElementChild.focus(); }
    });
    $('sankeyFilterOptions').addEventListener('keydown', event => {
        const options = [...$('sankeyFilterOptions').children], index = options.indexOf(document.activeElement);
        const next = event.key === 'ArrowDown' ? (index + 1) % options.length : event.key === 'ArrowUp' ? (index - 1 + options.length) % options.length : event.key === 'Home' ? 0 : event.key === 'End' ? options.length - 1 : -1;
        if (next >= 0 && options[next]) { event.preventDefault(); options[next].focus(); }
    });
    $('sankeyFilterPicker').addEventListener('keydown', event => {
        if (event.key === 'Escape' && !$('sankeyFilterPopup').hidden) { event.preventDefault(); event.stopPropagation(); closeSankeyFilterPicker(true); }
    });
    $('sankeyFilterPicker').addEventListener('focusout', event => {
        if (event.relatedTarget && !$('sankeyFilterPicker').contains(event.relatedTarget)) closeSankeyFilterPicker();
    });
    document.addEventListener('click', event => { if (!event.composedPath().includes($('sankeyFilterPicker'))) closeSankeyFilterPicker(); });
    $('sankeyFilterClose').addEventListener('click', () => closeSankeyFilterPicker(true));
    $('sankeyFilterClearField').addEventListener('click', () => {
        delete currentSankeyFilters()[$('sankeyFilterField').value]; updateSankeyFilters();
    });
    $('sankeyFilterReset').addEventListener('click', () => {
        state.sankeyFilters[state.sankey.measure] = {}; closeSankeyFilterPicker(); updateSankeyFilters();
    });
    function syncChordOptions() {
        const measure = $('chordMeasure').value, left = $('chordLeft').value;
        for (const option of $('chordRight').options) {
            option.disabled = option.value === left || (measure === 'dias' ? option.value !== 'fase' : measure === 'qualidade' ? option.value !== 'avaliacao' : measure === 'checklists' ? option.value !== 'modalidade' : !['categoria', 'modalidade'].includes(option.value));
        }
        if (measure === 'checklists' && left === 'modalidade') { $('chordLeft').value = 'area'; return syncChordOptions(); }
        if ($('chordRight').selectedOptions[0].disabled) $('chordRight').value = [...$('chordRight').options].find(o => !o.disabled).value;
    }
    $('sankeyPreset').addEventListener('change', () => {
        const preset = graph.sankeyPresets[$('sankeyPreset').value];
        if (preset) state.sankey = { measure: preset.measure, dimensions: [...preset.dimensions] };
        updateSankey();
    });
    $('sankeyDepth').addEventListener('change', () => {
        state.sankey.dimensions = graph.normalizeSankeyDimensions(state.sankey.dimensions, state.sankey.measure, $('sankeyDepth').value);
        updateSankey();
    });
    $('sankeyMeasure').addEventListener('change', () => {
        const measure = $('sankeyMeasure').value, preset = graph.sankeyPresets[measure === 'checklists' ? 'responsabilidade' : measure];
        state.sankey = { measure, dimensions: graph.normalizeSankeyDimensions(preset.dimensions, measure, state.sankey.dimensions.length) };
        updateSankey();
    });
    for (const id of ['funnelDimension', 'chordLeft', 'chordRight', 'chordMeasure']) $(id).addEventListener('change', () => {
        syncChordOptions();
        state.selection = null; draw(); renderDetails();
    });
    for (const id of ['execCompare', 'execOrder']) $(id).addEventListener('change', renderComparisons);
    $('execMotion').addEventListener('click', () => { state.paused = !state.paused; applyMotion(); });
    reducedMotion.addEventListener('change', () => { state.paused = reducedMotion.matches; draw(); });
    $('execClearSelection').addEventListener('click', () => { state.selection = null; draw(); renderDetails(); });
    for (const viewport of root.querySelectorAll('.executive__viewport')) {
        let drag = null, moved = false;
        viewport.addEventListener('pointerdown', event => {
            if (event.button !== 0) return;
            drag = { x: event.clientX, y: event.clientY, left: viewport.scrollLeft, top: viewport.scrollTop }; moved = false;
        });
        viewport.addEventListener('pointermove', event => {
            if (!drag) return;
            const dx = CIViewport.unscale(event.clientX - drag.x), dy = CIViewport.unscale(event.clientY - drag.y);
            if (Math.abs(dx) + Math.abs(dy) < 6 && !moved) return;
            moved = true; viewport.classList.add('is-dragging'); viewport.setPointerCapture(event.pointerId);
            viewport.scrollLeft = drag.left - dx; viewport.scrollTop = drag.top - dy; hoverTip.hidden = true;
        });
        const end = () => { drag = null; viewport.classList.remove('is-dragging'); };
        viewport.addEventListener('pointerup', end); viewport.addEventListener('pointercancel', end);
        viewport.addEventListener('click', event => { if (moved) { event.preventDefault(); event.stopPropagation(); moved = false; } }, true);
    }
    root.addEventListener('keydown', event => { if (event.key === 'Escape' && state.selection) { state.selection = null; draw(); renderDetails(); } });
    for (const control of root.querySelectorAll('[data-zoom]')) control.addEventListener('click', event => {
        const button = event.target.closest('button[data-step]');
        if (!button) return;
        const type = control.dataset.zoom, step = Number(button.dataset.step);
        const scale = state.zoom[type] = step === 0 ? 1 : Math.max(.5, Math.min(2, state.zoom[type] + step * .25));
        $(`${type}Chart`).style.width = `${scale * 100}%`;
        $(`${type}Chart`).style.minWidth = `${(type === 'sankey' ? state.sankeyWidth || 1200 : 900) * scale}px`;
        $(`${type}Chart`).style.setProperty('--chart-zoom', scale);
        control.querySelector('output').textContent = `${Math.round(scale * 100)}%`;
    });
    try {
        const saved = graph.restoreSankeyConfiguration(JSON.parse(localStorage.getItem('ci-executive-sankey-v2')));
        if (saved) state.sankey = saved;
    } catch { }
    try {
        const saved = JSON.parse(localStorage.getItem('ci-executive-sankey-filters-v1'));
        for (const measure of Object.keys(state.sankeyFilters)) state.sankeyFilters[measure] = graph.normalizeSankeyFilters(saved?.[measure], measure);
    } catch { }
    refreshSankeyControls();
    refreshSankeyFilters();
    syncChordOptions();
    applyMotion();
    loadOptions();
    loadData();
})();
