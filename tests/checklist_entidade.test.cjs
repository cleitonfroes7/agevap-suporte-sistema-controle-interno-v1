const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

function formulario(fetch) {
    const elementos = new Map();
    let preenchido = false;
    let confirmar = true;
    function elemento(id) {
        if (!elementos.has(id)) elementos.set(id, {
            value: '', disabled: false, innerHTML: '', style: {}, dataset: {},
            addEventListener() {}, querySelector: () => preenchido ? {} : null,
            querySelectorAll: () => [], appendChild() {}
        });
        return elementos.get(id);
    }
    const contexto = vm.createContext({
        document: { getElementById: elemento, addEventListener() {} },
        window: { confirm: () => confirmar, ChecklistApontamentos: { registros: () => [] } },
        fetch, console, URLSearchParams, alert() {}
    });
    const source = fs.readFileSync(path.join(__dirname, '../wwwroot/static/script_novo_checklist.js'), 'utf8');
    vm.runInContext(source.replace(/\}\)\(\);\s*$/, 'globalThis.hooks = { onTipoChecklistChange, normalizarEstrutura, renderPergunta, renderElementoNovo }; })();'), contexto);
    elemento('processo').value = '12';
    elemento('tipoChecklist').value = 'ato-convocatorio-p2';
    elemento('entidadeChecklist').value = 'AGEDOCE';
    return { elemento, hooks: contexto.hooks, preencher() { preenchido = true; }, cancelar() { confirmar = false; } };
}

const modelo = pergunta => ({ perguntas: [{ item: '32', elemento: '32- Documentação', sub_perguntas: [{ pergunta }] }] });

test('troca de entidade carrega modelo do processo e resposta antiga nao sobrescreve a atual', async () => {
    let resolverDoce;
    const urls = [];
    const form = formulario(async url => {
        urls.push(url);
        if (String(url).includes('entidade=AGEDOCE')) return await new Promise(resolve => { resolverDoce = resolve; });
        return { ok: true, json: async () => modelo('32.1 Modelo comum') };
    });
    const antigo = form.hooks.onTipoChecklistChange();
    form.elemento('entidadeChecklist').value = 'AGEVAP';
    await form.hooks.onTipoChecklistChange();
    resolverDoce({ ok: true, json: async () => modelo('32.1 Modelo AGEDOCE') });
    await antigo;
    assert.match(urls[0], /processo_id=12/);
    assert.match(form.elemento('perguntasDinamicas').innerHTML, /Modelo comum/);
    assert.doesNotMatch(form.elemento('perguntasDinamicas').innerHTML, /Modelo AGEDOCE/);
});

test('cancelar troca preserva entidade e preenchimento sem buscar outro modelo', async () => {
    let requisicoes = 0;
    const form = formulario(async () => { requisicoes++; return { ok: true, json: async () => modelo('32.1 Modelo AGEDOCE') }; });
    await form.hooks.onTipoChecklistChange();
    const html = form.elemento('perguntasDinamicas').innerHTML;
    form.preencher(); form.cancelar();
    form.elemento('entidadeChecklist').value = 'AGEVAP';
    await form.hooks.onTipoChecklistChange();
    assert.equal(form.elemento('entidadeChecklist').value, 'AGEDOCE');
    assert.equal(form.elemento('perguntasDinamicas').innerHTML, html);
    assert.equal(requisicoes, 1);
});

test('compatibilidade: NUP por pergunta do modelo antigo e observacao escapada', () => {
    const form = formulario(async () => {});
    const [elemento] = form.hooks.normalizarEstrutura([{ item: '32', elemento: 'Documentação', observacao: '<script>teste</script>', sub_perguntas: [{ pergunta: '32.1 Protocolo', nup_por_item: true }] }]);
    const html = form.hooks.renderElementoNovo(elemento, 0);
    assert.match(html, /class="js-item-nup"/);
    assert.match(html, /maxlength="1000"/);
    assert.match(html, /&lt;script&gt;teste&lt;\/script&gt;/);
    assert.doesNotMatch(html, /<script>teste/);
});

function fluxo(arquivo) {
    const contexto = vm.createContext({ document: { getElementById: () => ({ value: '' }), addEventListener() {} }, window: {}, console });
    const source = fs.readFileSync(path.join(__dirname, '../wwwroot/static', arquivo), 'utf8');
    vm.runInContext(source.replace(/\}\)\(\);\s*$/, 'globalThis.fluxo = { montarFluxoComCrono, extrairItensDoMarco }; })();'), contexto);
    return contexto.fluxo;
}

for (const arquivo of ['script_novo_checklist.js', 'script_editar_checklist.js']) {
    test(`${arquivo}: marcos 2 e 4 ficam apos os itens 27 e 32 do modelo comum`, () => {
        const hooks = fluxo(arquivo);
        const modelo = JSON.parse(fs.readFileSync(path.join(__dirname, '../wwwroot/static/perguntas_ato2.json'), 'utf8'));
        const elementos = modelo.perguntas.filter(p => p.item).map(p => ({ numero: Number(p.item) }));
        const marcos = modelo.perguntas.filter(p => p.marco).map((p, i) => ({ nome: p.marco, fase: p.marco, indice: i + 1 }));
        const html = hooks.montarFluxoComCrono(elementos, marcos, e => [e.numero], e => `[ITEM:${e.numero}]`, m => `[MARCO:${m.indice}]`);
        assert.ok(html.includes('[ITEM:27][MARCO:2][ITEM:28]'));
        assert.ok(html.includes('[ITEM:32][MARCO:4][ITEM:33]'));
        assert.deepEqual(Array.from(hooks.extrairItensDoMarco('Fase - item 27')), [27]);
        assert.deepEqual(Array.from(hooks.extrairItensDoMarco('Fase - itens 46 a 55')), Array.from({ length: 10 }, (_, i) => 46 + i));
    });

    test(`${arquivo}: todos os marcos da AGEDOCE ficam na sequencia dos seus documentos`, () => {
        const hooks = fluxo(arquivo);
        const modelo = JSON.parse(fs.readFileSync(path.join(__dirname, '../wwwroot/static/perguntas_agedoce_ato2.json'), 'utf8'));
        const elementos = modelo.perguntas.filter(p => p.item).map(p => ({ numero: Number(p.item) }));
        const marcos = modelo.perguntas.filter(p => p.marco).map((p, i) => ({ nome: p.marco, fase: p.marco, indice: i + 1 }));
        const html = hooks.montarFluxoComCrono(elementos, marcos, e => [e.numero], e => `[ITEM:${e.numero}]`, m => `[MARCO:${m.indice}]`);
        for (const [i, ultimo] of [26, 27, 35, 38, 45, 55, 59].entries()) {
            assert.ok(html.includes(`[ITEM:${ultimo}][MARCO:${i + 1}]`), `marco ${i + 1} apos item ${ultimo}`);
            if (ultimo < 59) assert.ok(html.includes(`[MARCO:${i + 1}][ITEM:${ultimo + 1}]`));
        }
        assert.equal((html.match(/\[MARCO:/g) || []).length, 7);
    });
}

test('documentos exclusivos da AGEDOCE possuem item inteiro e usam apenas o NUP do elemento', () => {
    const modelo = JSON.parse(fs.readFileSync(path.join(__dirname, '../wwwroot/static/perguntas_agedoce_ato2.json'), 'utf8'));
    const form = formulario(async () => {});
    const itens = modelo.perguntas.filter(p => p.item);
    assert.deepEqual(itens.map(p => Number(p.item)), Array.from({ length: 36 }, (_, i) => 24 + i));
    for (const numero of [46, 47, 48, 49, 50, 51, 52, 53, 54]) {
        const item = itens.find(p => p.item === String(numero));
        const [elemento] = form.hooks.normalizarEstrutura([item]);
        const html = form.hooks.renderElementoNovo(elemento, numero);
        assert.equal((html.match(/class="js-elemento-nup"/g) || []).length, 1);
        assert.doesNotMatch(html, /class="js-item-nup"/);
        assert.match(item.sub_perguntas.at(-1).pergunta, /Outros apontamentos/);
    }
});
