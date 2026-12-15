const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

function carregarImpressao(arquivo) {
    const contexto = vm.createContext({
        document: { getElementById: () => null, addEventListener() {},
            createElement: () => ({}), head: { appendChild() {} } },
        window: { location: { origin: 'http://teste.local' }, addEventListener() {} },
        console: { log() {} }
    });
    let source = fs.readFileSync(path.join(__dirname, '../wwwroot/static', arquivo), 'utf8');
    if (arquivo.includes('detalhe')) {
        source = source.replace(/\}\)\(\);\s*$/, 'globalThis.imprimir = gerarHTMLImpressaoAGEVAP; })();');
    } else {
        source += '\nglobalThis.imprimir = gerarHTMLImpressaoAGEVAP;';
    }
    vm.runInContext(source, contexto);
    return contexto.imprimir;
}

for (const arquivo of ['script_detalhe_checklist.js', 'script_lista_checklist.js']) {
    for (const entidade of ['AGEDOCE', 'AGEVAP']) {
        for (const analise of ['conforme', 'nao_conforme', '', 'nao_se_aplica']) {
            test(`${arquivo}: ${entidade} / ${analise || 'pendente'} imprime resumo e preserva regras`, () => {
                const html = carregarImpressao(arquivo)({
                    checklist: { entidade, tipo: 'ato-convocatorio-p2', processo: { numero: '12345/2026' } },
                    area: 'Área', gestor: 'Gestor', competencia: 'ANA', nomeUsuario: 'Responsável',
                    elementos: [{ id: 1, elemento: '28 - AVISO DE SELEÇÃO', data_elemento: '2026-12-15', nup: 'NUP-ELEMENTO' }],
                    itens: [{ elemento_id: 1, pergunta: '28.1 Pergunta interna', analise,
                        justificativa: 'Corrigir documento', categoria: 'Documento incompleto', nup: 'NUP-SUBITEM' }]
                });
                const detalhes = html.split('Detalhamento por Elemento</span></div>')[1].split('<div class="print-block-keep">')[0];
                assert.doesNotMatch(html, /28\.1 Pergunta interna|NUP-SUBITEM/);
                if (analise === 'nao_se_aplica') {
                    assert.doesNotMatch(detalhes, /elem-card/);
                    return;
                }
                assert.match(detalhes, /28 - AVISO DE SELEÇÃO/);
                assert.match(detalhes, /NUP-ELEMENTO/);
                assert.ok(detalhes.includes(analise === '' ? 'Em preenchimento' : analise === 'nao_conforme' ? 'Não Conforme' : 'Conforme'));
                assert.equal(detalhes.includes('Corrigir documento'), analise === 'nao_conforme');
                assert.equal(detalhes.includes('item(ns) sem resposta'), analise === '');
                assert.equal(html.includes('Tratativa pendente.'), analise === 'nao_conforme');
                assert.equal(html.includes('Recomendamos o prosseguimento'), analise === 'conforme');
            });
        }
    }
}
