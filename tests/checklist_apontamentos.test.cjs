const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { registros, completos, coletar } = require('../wwwroot/static/checklist_apontamentos.js');

test('apontamentos mantêm categorias, IDs e texto legado sem atribuir categorias novas', () => {
    const origem = { id: 1, justificativa: 'Legado\n• Segundo texto', categoria: 'Outro' };
    const filho = { id: 4, apontamento_origem_id: 1, justificativa: 'Sem assinatura', categoria: 'Assinatura ausente' };
    const lista = registros(origem, [origem, filho, { id: 5, apontamento_origem_id: 2 }]);
    assert.deepEqual(lista, [
        { id: 1, texto: 'Legado\n• Segundo texto', categoria: 'Outro' },
        { id: 4, texto: 'Sem assinatura', categoria: 'Assinatura ausente' }
    ]);
    assert.ok(completos(lista));
    assert.equal(completos([...lista, { texto: 'Novo', categoria: '' }]), false);
    assert.equal(completos([]), false);
});

test('coleta mantém associação individual e não envia apontamentos inativos', () => {
    const campo = (id, texto, categoria) => ({ dataset: { apontamentoId: id }, querySelector: seletor => ({ value: seletor.includes('categoria') ? categoria : texto }) });
    let analise = 'nao_conforme';
    const card = { querySelector: () => ({ value: analise }), querySelectorAll: () => [campo('1', ' Primeira ', 'Outro'), campo('0', 'Segunda', 'Documento ausente')] };
    assert.deepEqual(coletar(card), [{ id: 1, texto: 'Primeira', categoria: 'Outro' }, { id: 0, texto: 'Segunda', categoria: 'Documento ausente' }]);
    analise = 'conforme';
    assert.deepEqual(coletar(card), []);
});

const raiz = path.join(__dirname, '../wwwroot/static');
const arquivos = fs.readdirSync(raiz).filter(f => /^perguntas.*\.json$/.test(f));
const modelos = arquivos.flatMap(nome => {
    const texto = fs.readFileSync(path.join(raiz, nome), 'utf8').replace(/^\uFEFF/, '');
    try { return [{ nome, json: JSON.parse(texto) }]; } catch { return []; } // Some unrelated templates remain unpublished.
});
const normalizar = texto => texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

test('perguntas equivalentes foram corrigidas em todos os modelos publicados', () => {
    for (const { nome, json } of modelos) {
        const perguntas = (json.perguntas || []).flatMap(e => e.sub_perguntas || []).map(p => p.pergunta);
        for (const pergunta of perguntas) {
            assert.doesNotMatch(pergunta, /O código do item está correto|menos de seis meses|objeto da contratação descrito no ETP/, nome);
            if (/informações do fornecedor/.test(pergunta)) assert.match(pergunta, /\([^)]*assinatura[^)]*\)/, nome);
        }
    }
});

test('novos itens ficam ao final de cada seção e antes de Outros apontamentos', () => {
    let termos = 0, dfds = 0, etps = 0;
    for (const { nome, json } of modelos) for (const elemento of json.perguntas || []) {
        const titulo = normalizar(elemento.elemento || '');
        const perguntas = (elemento.sub_perguntas || []).map(p => p.pergunta);
        if (titulo.includes('termo de referencia')) {
            termos++;
            assert.equal(perguntas.filter(p => /Plano de Contratações Anual/.test(p)).length, 0, nome);
            assert.match(perguntas.at(-1), /Outros apontamentos/, nome);
            assert.match(perguntas.at(-2), /quantitativo.*coerente com o ETP/, nome);
            for (const trecho of ['especificação', 'obrigações da contratada', 'obrigações da contratante', 'código CATMAS', 'fonte dos recursos', 'garantia', 'apêndices', 'legislação aplicável'])
                assert.ok(perguntas.some(p => p.includes(trecho)), `${nome}: ${trecho}`);
        }
        if (titulo.includes('documento de formalizacao da demanda')) {
            dfds++;
            assert.match(perguntas.at(-2), /Plano de Contratações Anual/, nome);
            assert.ok(perguntas.some(p => p.includes('revisão do documento utilizado corresponde à vigente no SGQ')), nome);
        }
        if (titulo.includes('estudo tecnico preliminar')) {
            etps++;
            assert.match(perguntas.at(-2), /relatório do CATMAS/, nome);
        }
        if (json.versao === '2026-12-11' && perguntas.length) {
            const numeros = perguntas.map(p => p.match(/^(\d+\.\d+) /)?.[1]);
            assert.equal(new Set(numeros).size, numeros.length, nome);
        }
    }
    assert.equal(termos, 4);
    assert.equal(dfds, 2);
    assert.equal(etps, 2);
});
