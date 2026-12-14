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

test('NUP por pergunta fica disponivel antes de responder e observacao e escapada', () => {
    const form = formulario(async () => {});
    const [elemento] = form.hooks.normalizarEstrutura([{ item: '32', elemento: 'Documentação', observacao: '<script>teste</script>', sub_perguntas: [{ pergunta: '32.1 Protocolo', nup_por_item: true }] }]);
    const html = form.hooks.renderElementoNovo(elemento, 0);
    assert.match(html, /class="js-item-nup"/);
    assert.match(html, /maxlength="1000"/);
    assert.match(html, /&lt;script&gt;teste&lt;\/script&gt;/);
    assert.doesNotMatch(html, /<script>teste/);
});
