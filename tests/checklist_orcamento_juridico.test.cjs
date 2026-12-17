const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const raiz = path.join(__dirname, '..');
const normalizar = texto => texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
const modelos = ['perguntas_ato1.json', 'perguntas_ato2.json', 'perguntas_pedido_dispensa1.json',
    'perguntas_pedido_dispensa2.json', 'perguntas_agegoias_consulta1.json', 'perguntas_agegoias_selecao1.json'];
const valor = 'O valor solicitado corresponde à composição do valor máximo estimado para contratação?';
const assinatura = 'O documento está assinado por todos?';
const rubrica = 'O valor dotado está compatível com a rubrica do PCA, POA ou PAP?';

test('novas perguntas mantêm solicitação e resposta orçamentária distintas em todos os modelos equivalentes', () => {
    const contagem = { planilha: 0, solicitacao: 0, informacao: 0, juridica: 0 };
    for (const nome of modelos) {
        const modelo = JSON.parse(fs.readFileSync(path.join(raiz, 'wwwroot/static', nome), 'utf8'));
        for (const elemento of modelo.perguntas) {
            if (!elemento.sub_perguntas) continue;
            const titulo = normalizar(elemento.elemento).replace(/^\d+\s*[-–]\s*/, '').trim();
            const textos = elemento.sub_perguntas.map(p => p.pergunta.replace(/^\d+\.\d+\s*/, ''));
            let grupo, novos;
            if (/planilha orcamentaria|quadro comparativo/.test(titulo)) {
                grupo = 'planilha'; novos = ['A data da tabela de referência está informada?'];
            } else if (titulo.startsWith('solicitacao de disponibilidade de dotacao orcamentaria')) {
                grupo = 'solicitacao'; novos = [valor, assinatura];
                assert.ok(!textos.includes(rubrica), `${nome}: a resposta não pertence à solicitação`);
            } else if (titulo.startsWith('informacao quanto') && titulo.includes('disponibilidade de dotacao orcamentaria')) {
                grupo = 'informacao'; novos = [valor, rubrica, assinatura];
            } else if (titulo === 'analise juridica' || titulo.startsWith('analise de conformidade processual e juridica')) {
                const instrumento = nome === 'perguntas_ato2.json' ? 'convocatório' : 'jurídico';
                grupo = 'juridica'; novos = ['O número do processo está correto?', `O número do instrumento ${instrumento} está correto?`,
                    'O objeto está correto e corresponde à contratação?', 'O documento está devidamente assinado?'];
            } else continue;
            contagem[grupo]++;
            const outros = textos.findIndex(texto => /outros apontamentos/i.test(texto));
            const fim = outros < 0 ? textos.length : outros;
            assert.deepEqual(textos.slice(fim - novos.length, fim), novos, `${nome}: ${titulo}`);
            assert.equal(new Set(textos).size, textos.length, `${nome}: sem duplicar perguntas`);
            elemento.sub_perguntas.forEach((p, i) => {
                assert.equal(p.pergunta.match(/^(\d+)\.(\d+) /)[2], String(i + 1), `${nome}: numeração sequencial`);
            });
            if (outros >= 0) assert.equal(outros, textos.length - 1);
        }
    }
    assert.deepEqual(contagem, { planilha: 5, solicitacao: 4, informacao: 4, juridica: 6 });
});

function sandbox(nome) {
    let impresso = '';
    const pagina = { style: {}, contentWindow: { focus() {}, print() {}, document: {
        open() {}, write(html) { impresso += html; }, close() {}
    } } };
    const contexto = vm.createContext({
        window: { location: { origin: 'http://checklist.test' }, addEventListener() {} },
        document: { getElementById: () => null, addEventListener() {}, createElement: () => pagina,
            head: { appendChild() {} },
            body: { appendChild() {}, removeChild() {} } },
        console: { ...console }, setTimeout() {},
        fetch: async () => ({ ok: true, json: async () => ({ usuario: { name: 'Responsável de teste' } }) }),
        alert(mensagem) { throw new Error(mensagem); }
    });
    vm.runInContext(fs.readFileSync(path.join(raiz, 'wwwroot/static', nome), 'utf8'), contexto);
    return { contexto, html: () => impresso };
}

const checklist = {
    id: 1, numero_processo: '12345.123456/2026', modalidade: 'dispensa', status: 'concluido',
    elementos: [{ id: 1, elemento: '19 - ANÁLISE JURÍDICA', nup: '123', data_elemento: '2026-12-11' }],
    itens: [{ elemento_id: 1, pergunta: '19.2 O número do processo está correto?', analise: 'nao_conforme',
        categoria: 'Informação divergente', justificativa: 'Conferir número' }], crono_analises: []
};

function verificarImpressao(html) {
    assert.doesNotMatch(html, /Manifestação da Assessoria Jurídica|A Assessoria Jurídica atesta|óbices jurídicos/);
    assert.match(html, /Parecer Controle Interno/);
    assert.match(html, /19 - ANÁLISE JURÍDICA/);
    assert.match(html, /12345\.123456\/2026/);
    assert.match(html, /Informação divergente/);
    assert.match(html, /Conferir número/);
}

test('impressão pela listagem mantém parecer CI e achados jurídicos sem manifestação automática', () => {
    const { contexto } = sandbox('script_lista_checklist.js');
    contexto.dadosImpressao = { checklist, elementos: checklist.elementos, itens: checklist.itens, nomeUsuario: 'Responsável de teste' };
    verificarImpressao(vm.runInContext('gerarHTMLImpressaoAGEVAP(dadosImpressao)', contexto));
});

test('botão de impressão do detalhe remove o campo e mantém as respostas e categorias', async () => {
    const { contexto, html } = sandbox('script_detalhe_checklist.js');
    await contexto.window.imprimirChecklistDetalhado(checklist);
    verificarImpressao(html());
});

test('impressao AGEDOCE resume documento conforme sem perguntas e NUPs de subitens', async () => {
    const doce = {
        ...checklist, entidade: 'AGEDOCE', tipo: 'ato-convocatorio-p2', modelo_versao: 'teste',
        elementos: [{ id: 1, elemento: '32- DOCUMENTAÇÃO DO CERTAME', nup: '', data_elemento: '2026-12-14' }],
        itens: [{ elemento_id: 1, pergunta: '32.1 Protocolo de recebimento', analise: 'conforme', nup: '100<script>; 200' }]
    };
    const lista = sandbox('script_lista_checklist.js');
    lista.contexto.dadosImpressao = { checklist: doce, elementos: doce.elementos, itens: doce.itens };
    const htmlLista = vm.runInContext('gerarHTMLImpressaoAGEVAP(dadosImpressao)', lista.contexto);
    const detalhe = sandbox('script_detalhe_checklist.js');
    await detalhe.contexto.window.imprimirChecklistDetalhado(doce);
    for (const html of [htmlLista, detalhe.html()]) {
        assert.match(html, /32- DOCUMENTAÇÃO DO CERTAME/);
        assert.doesNotMatch(html, /32\.1 Protocolo de recebimento/);
        assert.doesNotMatch(html, /100&lt;script&gt;; 200/);
        assert.doesNotMatch(html, /100<script>/);
    }
});
