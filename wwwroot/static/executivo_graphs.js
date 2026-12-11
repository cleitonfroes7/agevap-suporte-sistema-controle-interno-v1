/* Geometry and accounting adapted from dash_orcamentario's three visualizations. */
((root, factory) => {
    const api = factory();
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.CIExecutiveGraphs = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, () => {
    const nodeId = (dimension, label) => JSON.stringify([dimension, label]);
    const linkId = (source, target, origin) => JSON.stringify([source, target, origin]);
    const weight = row => row.peso === undefined ? 1 : Number(row.peso);
    const sankeyDimensions = {
        modalidade: 'Modalidade', tipo: 'Tipo de checklist', situacao: 'Situação do checklist',
        avaliacao: 'Resultado dos itens', tratativa: 'Ajustes do checklist',
        diretoriaEntidade: 'Diretoria / entidade', diretoria: 'Diretoria', entidade: 'Entidade (vínculo explícito)', area: 'Área responsável',
        categoria: 'Categoria da NC', fase: 'Fase da cronoanálise'
    };
    const sankeyPresets = {
        qualidade: { measure: 'qualidade', dimensions: ['diretoriaEntidade', 'modalidade', 'avaliacao', 'tratativa', 'area', 'categoria'] },
        nc: { measure: 'nc', dimensions: ['diretoriaEntidade', 'modalidade', 'situacao', 'area', 'categoria'] },
        dias: { measure: 'dias', dimensions: ['diretoriaEntidade', 'modalidade', 'situacao', 'area', 'fase'] },
        responsabilidade: { measure: 'checklists', dimensions: ['diretoriaEntidade', 'modalidade', 'tipo', 'situacao', 'area'] }
    };
    function availableSankeyDimensions(measure) {
        return Object.keys(sankeyDimensions).filter(key => key !== 'avaliacao' || measure === 'qualidade')
            .filter(key => key !== 'categoria' || ['nc', 'qualidade'].includes(measure))
            .filter(key => key !== 'fase' || measure === 'dias');
    }
    function normalizeSankeyDimensions(input, measure, count) {
        const allowed = availableSankeyDimensions(measure);
        const preset = sankeyPresets[measure === 'checklists' ? 'responsabilidade' : measure] || sankeyPresets.qualidade;
        const size = Math.max(2, Math.min(6, allowed.length, Math.trunc(Number(count)) || preset.dimensions.length));
        let dimensions = [...new Set((input || []).filter(key => allowed.includes(key)))];
        if (!dimensions.length) dimensions = [...preset.dimensions];
        if (dimensions.length > size) dimensions = [...dimensions.slice(0, size - 1), dimensions.at(-1)];
        for (const key of [...preset.dimensions, ...allowed]) {
            if (dimensions.length >= size) break;
            if (!dimensions.includes(key)) dimensions.splice(Math.max(0, dimensions.length - 1), 0, key);
        }
        return dimensions;
    }
    function restoreSankeyConfiguration(saved) {
        if (!saved || !['qualidade', 'nc', 'dias', 'checklists'].includes(saved.measure) || !Array.isArray(saved.dimensions)) return null;
        const previous = {
            qualidade: ['modalidade', 'avaliacao', 'tratativa', 'area', 'categoria'],
            nc: ['modalidade', 'situacao', 'area', 'categoria'], dias: ['modalidade', 'situacao', 'area', 'fase'],
            checklists: ['modalidade', 'tipo', 'situacao', 'area']
        };
        if ((saved.version || 0) < 3 && JSON.stringify(saved.dimensions) === JSON.stringify(previous[saved.measure])) {
            const preset = sankeyPresets[saved.measure === 'checklists' ? 'responsabilidade' : saved.measure];
            return { measure: preset.measure, dimensions: [...preset.dimensions] };
        }
        return { measure: saved.measure, dimensions: normalizeSankeyDimensions(saved.dimensions, saved.measure, saved.dimensions.length) };
    }
    const sankeyFilterFields = measure => [...availableSankeyDimensions(measure), 'contrato', 'resultado', 'incidencia'];
    function normalizeSankeyFilters(filters, measure) {
        if (!filters || typeof filters !== 'object' || Array.isArray(filters)) return {};
        return Object.fromEntries(sankeyFilterFields(measure).filter(field => Array.isArray(filters[field]))
            .map(field => [field, [...new Set(filters[field].filter(value => typeof value === 'string' && value.trim()).map(value => value.trim()))]])
            .filter(([, values]) => values.length));
    }
    const filterValues = (row, field) => field === 'contrato'
        ? row.contratos?.length ? row.contratos : ['__SEM_CONTRATO__']
        : typeof row[field] === 'string' && row[field] ? [row[field]] : [];
    function filterSankeyRows(rows, filters, ignoredField) {
        return rows.filter(row => Object.entries(filters || {}).every(([field, values]) =>
            field === ignoredField || !values.length || filterValues(row, field).some(value => values.includes(value))));
    }
    function sankeyFilterOptions(rows, field, filters = {}) {
        const available = new Set(filterSankeyRows(rows, filters, field).flatMap(row => filterValues(row, field)));
        return [...new Set([...available, ...(filters[field] || [])])].map(value => ({ value, available: available.has(value) }))
            .sort((a, b) => a.value.localeCompare(b.value, 'pt-BR', { numeric: true }));
    }
    const searchKey = value => String(value).normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[_/\-]+/g, ' ').replace(/\s+/g, ' ').trim();
    const matchesFilterSearch = (label, query) => searchKey(label).includes(searchKey(query));
    const matchesSankeyLink = (row, link) => (!link.assessment || row.avaliacao === link.assessment) && link.prefix.every(([dimension, label]) => row[dimension] === label);
    function treatment(row) {
        if (row.naoConformes > 0) return row.ajustesConfirmados === true ? 'Ajustes confirmados' : 'Sem confirmação de ajustes';
        return row.conformes > 0 ? 'Sem NC registradas' : 'Sem avaliação aplicável';
    }
    function selectMotionLinks(links, measure, limit = 8) {
        const ordered = links.filter(l => Number.isFinite(l.value) && l.value > 0).sort((a, b) => b.value - a.value);
        const response = l => l.assessment || l.right || (l.sourceDimension === 'avaliacao' ? l.sourceLabel : l.targetDimension === 'avaliacao' ? l.targetLabel : '');
        const half = Math.ceil(limit / 2);
        const priority = measure === 'qualidade'
            ? [...ordered.filter(l => response(l) === 'Não conforme').slice(0, half), ...ordered.filter(l => response(l) === 'Conforme').slice(0, half), ...ordered]
            : ordered;
        return [...new Set(priority.map(l => l.id))].slice(0, limit);
    }
    function measuredRows(rows, measure) {
        rows = rows.map(row => ({ ...row, tratativa: treatment(row),
            diretoria: row.diretoria || 'Diretoria não identificada', entidade: row.entidade || 'Entidade não identificada',
            diretoriaEntidade: row.diretoriaEntidade || row.diretoria || 'Diretoria não identificada' }));
        if (measure === 'qualidade') return rows.flatMap(row => [
            { ...row, avaliacao: 'Conforme', categoria: 'Conforme — sem categoria de NC', tratativa: 'Sem NC para tratar', peso: row.conformes },
            ...(row.categorias?.length ? row.categorias : [{ categoria: 'Sem categoria', quantidade: row.naoConformes }])
                .map(category => ({ ...row, avaliacao: 'Não conforme', categoria: category.categoria, peso: category.quantidade }))
        ].filter(r => Number.isFinite(r.peso) && r.peso > 0));
        if (measure === 'nc') return rows.flatMap(row => row.categorias.filter(c => c.quantidade > 0)
            .map(c => ({ ...row, categoria: c.categoria, peso: c.quantidade })));
        if (measure === 'dias') return rows.flatMap(row => (row.fases || []).filter(f => Number.isFinite(f.dias) && f.dias > 0)
            .map(f => ({ ...row, fase: f.nome, peso: f.dias })));
        return rows.map(row => ({ ...row, peso: 1 }));
    }
    function distributeLabels(items, top, bottom, gap = 8) {
        const sorted = [...items].sort((a, b) => a.center - b.center);
        const positions = sorted.map(item => Math.max(top, item.center - item.height / 2));
        for (let i = 1; i < positions.length; i++) positions[i] = Math.max(positions[i], positions[i - 1] + sorted[i - 1].height + gap);
        if (positions.length) positions[positions.length - 1] = Math.min(positions.at(-1), bottom - sorted.at(-1).height);
        for (let i = positions.length - 2; i >= 0; i--) positions[i] = Math.min(positions[i], positions[i + 1] - sorted[i].height - gap);
        return new Map(sorted.map((item, index) => [item.id, positions[index]]));
    }
    function sankeyGraph(rows, dimensions) {
        const nodes = new Map();
        const links = new Map();
        for (const row of rows) {
            const value = weight(row);
            if (!Number.isFinite(value) || value <= 0) continue;
            const origin = row[dimensions[0]];
            dimensions.forEach((dimension, depth) => {
                const label = row[dimension];
                const id = nodeId(dimension, label);
                if (!nodes.has(id)) nodes.set(id, { id, label, dimension, depth, value: 0 });
                nodes.get(id).value += value;
                if (depth) {
                    const source = nodeId(dimensions[depth - 1], row[dimensions[depth - 1]]);
                    const prefix = dimensions.slice(0, depth + 1).map(key => [key, row[key]]);
                    const id = linkId(source, nodeId(dimension, label), JSON.stringify([prefix, row.avaliacao || null]));
                    if (!links.has(id)) links.set(id, { id, source, target: nodeId(dimension, label), origin, prefix,
                        assessment: row.avaliacao, value: 0, sourceDimension: dimensions[depth - 1], targetDimension: dimension, sourceLabel: row[dimensions[depth - 1]], targetLabel: label });
                    links.get(id).value += value;
                }
            });
        }
        return { nodes: [...nodes.values()].sort((a, b) => a.depth - b.depth || b.value - a.value || a.label.localeCompare(b.label, 'pt-BR')), links: [...links.values()] };
    }

    function connections(rows, left, right, measure) {
        if (left === right) return [];
        const pairs = new Map();
        for (const row of measuredRows(rows, measure || (right === 'categoria' ? 'nc' : 'checklists'))) {
            const values = [{ label: row[right], value: weight(row) }];
            for (const entry of values) {
                if (!(entry.value > 0) || !Number.isFinite(entry.value)) continue;
                const id = JSON.stringify([row[left], entry.label]);
                if (!pairs.has(id)) pairs.set(id, { id, left: row[left], right: entry.label, value: 0, ids: new Set() });
                const pair = pairs.get(id);
                pair.value += entry.value;
                pair.ids.add(row.id);
            }
        }
        return [...pairs.values()].sort((a, b) => b.value - a.value || a.left.localeCompare(b.left, 'pt-BR') || a.right.localeCompare(b.right, 'pt-BR'));
    }

    const point = (radius, angle) => `${radius * Math.cos(angle)},${radius * Math.sin(angle)}`;
    const arc = (radius, start, end) => `A${radius},${radius} 0 ${end - start > Math.PI ? 1 : 0} 1 ${point(radius, end)}`;
    const groupPath = (group, radius = 210) => `M${point(radius, group.start)}${arc(radius, group.start, group.end)}`;

    function chordLayout(pairs) {
        const total = pairs.reduce((sum, pair) => sum + pair.value, 0);
        if (!Number.isFinite(total) || total <= 0) return { groups: [], ribbons: [], total: 0 };
        const sides = ['left', 'right'].map(side => {
            const sums = new Map();
            for (const pair of pairs) sums.set(pair[side], (sums.get(pair[side]) || 0) + pair.value);
            return [...sums].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0], 'pt-BR'));
        });
        const gap = Math.min(.035, .5 / Math.max(...sides.map(side => side.length)));
        const span = Math.PI - .24 - gap * Math.max(...sides.map(side => side.length));
        const scale = span / total;
        const groups = [];
        sides.forEach((entries, index) => {
            const side = index === 0 ? 'left' : 'right';
            let cursor = index === 0 ? Math.PI / 2 + .12 : -Math.PI / 2 + .12;
            for (const [label, value] of entries) {
                groups.push({ id: nodeId(side, label), label, side, value, start: cursor, end: cursor + value * scale });
                cursor += value * scale + gap;
            }
        });
        const byId = new Map(groups.map(group => [group.id, group]));
        const cursors = new Map(groups.map(group => [group.id, group.start]));
        const ribbons = pairs.map(pair => {
            const leftId = nodeId('left', pair.left);
            const rightId = nodeId('right', pair.right);
            const a = cursors.get(leftId), b = cursors.get(rightId), size = pair.value * scale;
            cursors.set(leftId, a + size);
            cursors.set(rightId, b + size);
            return { ...pair, leftId, rightId, motionPath: `M${point(194, a + size / 2)}Q0,0 ${point(194, b + size / 2)}`,
                path: `M${point(200, a)}${arc(200, a, a + size)}Q0,0 ${point(200, b)}${arc(200, b, b + size)}Q0,0 ${point(200, a)}Z` };
        });
        return { groups, ribbons, total, byId };
    }

    function funnelGroups(rows, dimension) {
        const order = ['Em preenchimento', 'Com pendências', 'Ajustes confirmados', 'Sem não conformidades', 'Somente não se aplica', 'Sem avaliação', 'Situação não informada'];
        const groups = new Map();
        for (const row of rows) {
            const label = row[dimension];
            if (!groups.has(label)) groups.set(label, { label, count: 0, avaliados: 0, naoConformes: 0, tempos: [], ids: new Set() });
            const group = groups.get(label);
            group.count++;
            group.avaliados += row.conformes + row.naoConformes;
            group.naoConformes += row.naoConformes;
            if (Number.isFinite(row.tempoDias)) group.tempos.push(row.tempoDias);
            group.ids.add(row.id);
        }
        return [...groups.values()].sort((a, b) => dimension === 'resultado'
            ? order.indexOf(a.label) - order.indexOf(b.label)
            : b.count - a.count || a.label.localeCompare(b.label, 'pt-BR'));
    }

    function coverageGroups(rows) {
        const answered = rows.filter(r => r.conformes + r.naoConformes > 0);
        const completed = answered.filter(r => r.concluido === true || r.situacao === 'Concluído');
        return [
            ['Checklists no recorte', rows],
            ['Com avaliação aplicável', answered],
            ['Concluídos e avaliados', completed],
            ['Concluídos sem NC', completed.filter(r => r.naoConformes === 0)]
        ].map(([label, entries]) => ({ label, count: entries.length, ids: new Set(entries.map(r => r.id)),
            avaliados: entries.reduce((s, r) => s + r.conformes + r.naoConformes, 0),
            naoConformes: entries.reduce((s, r) => s + r.naoConformes, 0), tempos: entries.map(r => r.tempoDias).filter(Number.isFinite) }));
    }
    function coverageSegments(groups) {
        const total = groups[0]?.count || 1, center = 550, step = 125;
        return groups.map((group, i) => {
            const topWidth = 400 * group.count / total, bottomWidth = 400 * (groups[i + 1]?.count ?? group.count) / total;
            const y = 65 + i * step, bottom = y + step;
            return { path: `M${center-topWidth/2},${y}L${center+topWidth/2},${y}L${center+bottomWidth/2},${bottom}L${center-bottomWidth/2},${bottom}Z`,
                middle: (y + bottom) / 2, middleWidth: (topWidth + bottomWidth) / 2, top: y, bottom, height: groups.length * step + 95 };
        });
    }

    // The silhouette follows the reference; quantities live in the adjacent labels.
    function funnelSegments(count) {
        if (!Number.isInteger(count) || count <= 0) return [];
        const height = Math.max(460, count * 92), center = 550;
        const knots = [0, .425, .583, .793, 1], widths = [400, 166, 96, 58, 58];
        const profile = t => {
            const k = Math.min(3, Math.max(0, knots.findIndex((end, i) => i > 0 && t <= end) - 1));
            const span = knots[k + 1] - knots[k], u = (t - knots[k]) / span, delta = widths[k + 1] - widths[k];
            return { width: widths[k] + delta * (3 * u * u - 2 * u * u * u), slope: delta * 6 * u * (1 - u) / span };
        };
        return Array.from({ length: count }, (_, index) => {
            const start = index / count, end = (index + 1) / count;
            const boundaries = [start, ...knots.filter(t => t > start && t < end), end];
            const y = 65 + start * height, bottom = 65 + end * height;
            const topWidth = profile(start).width, bottomWidth = profile(end).width;
            const side = (points, direction) => points.slice(1).map((t, i) => {
                const prior = points[i], a = profile(prior), b = profile(t), dy = (t - prior) * height;
                const ax = center + direction * a.width / 2, bx = center + direction * b.width / 2;
                return `C${ax + direction * a.slope * (t - prior) / 6},${65 + prior * height + dy / 3} ${bx - direction * b.slope * (t - prior) / 6},${65 + t * height - dy / 3} ${bx},${65 + t * height}`;
            }).join(' ');
            return { middle: (y + bottom) / 2, middleWidth: profile((start + end) / 2).width,
                path: `M${center - topWidth / 2},${y}H${center + topWidth / 2} ${side(boundaries, 1)} H${center - bottomWidth / 2} ${side([...boundaries].reverse(), -1)}Z`, height: height + 95 };
        });
    }
    return { sankeyGraph, connections, chordLayout, groupPath, funnelGroups, funnelSegments, coverageGroups, coverageSegments, distributeLabels, measuredRows, selectMotionLinks,
        sankeyDimensions, sankeyPresets, availableSankeyDimensions, normalizeSankeyDimensions, restoreSankeyConfiguration, matchesSankeyLink,
        sankeyFilterFields, normalizeSankeyFilters, filterSankeyRows, sankeyFilterOptions, matchesFilterSearch };
});
