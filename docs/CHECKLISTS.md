# Como os checklists sao gerados

## Fluxo atual

1. `Views/Dashboard/novo_checklist.cshtml` lista os 15 tipos de checklist.
2. `wwwroot/static/script_novo_checklist.js` associa cada tipo a um arquivo em `/static/perguntas_*.json`.
3. Ao selecionar o tipo, o navegador faz `fetch` do JSON. O cache em memoria evita repetir a leitura na mesma pagina.
4. O JavaScript normaliza elementos, subperguntas e marcos e monta os campos da tela.
5. Ao salvar, o navegador envia os textos das perguntas junto com respostas, categorias, datas e marcos para `/novo-checklist`.
6. `ChecklistService.CriarChecklistAsync` valida o processo e alguns campos obrigatorios, e grava uma copia em `checklist`, `elemento`, `item` e `crono_analise`.
7. A edicao e a consulta carregam as perguntas ja gravadas no MySQL. Nao releem o JSON original.

Portanto, o JSON e o catalogo de modelos. As respostas e uma copia das perguntas ja ficam no banco. Alterar um arquivo nao reescreve automaticamente checklists antigos, o que preserva o conteudo historico.

## Achados da verificacao

Foram encontrados 15 arquivos mapeados. Doze possuem JSON valido; estes tres estao vazios e nao podem ser carregados por `response.json()`:

- `perguntas_inexigibilidade1.json`
- `perguntas_inexigibilidade2.json`
- `perguntas_inexigibilidade3.json`

Os conteudos de inexigibilidade precisam ser definidos e revisados pelo responsavel pelo formulario. Nao foram inventadas perguntas para preencher esses arquivos.

Ha quatro divergencias de identificador:

| Arquivo | Tipo selecionado na tela | Campo tipo no JSON |
| --- | --- | --- |
| perguntas_gestor.json | gestor-unico | gestor |
| perguntas_ato2.json | ato-convocatorio-p2 | ato_parte_2 |
| perguntas_ato3.json | ato-convocatorio-p3 | ato_parte_3 |
| perguntas_pedido_dispensa1.json | pedido-cot-dispensa-p1 | pedido-cot-dispensa-p |

Essas divergencias nao impedem diretamente a selecao atual, pois o JavaScript usa seu proprio mapa e ignora o campo tipo do arquivo. Elas dificultam uma futura validacao centralizada.

O modelo Gestor usa perguntas simples, enquanto os demais usam elementos com sub_perguntas e marcos. O Gestor nao define cronos; a validacao de conclusao foi ajustada para respeitar essa particularidade.

Nenhum dos 15 modelos informa uma versao. Tambem nao existe uma referencia estavel de pergunta/modelo no banco: os itens guardam o texto e o ID da instancia do checklist.

O servidor recebe as perguntas do cliente e nao as compara com um catalogo oficial. Mesmo um usuario autorizado pode enviar um payload com perguntas alteradas ou omitidas. Trocar arquivos por tabelas, isoladamente, nao resolve essa lacuna.

## Recomendacao

JSON e adequado para formularios que mudam pouco e sao mantidos junto com o codigo. A necessidade imediata e controlar o catalogo e sua versao.

Uma evolucao gradual pode manter os arquivos, com:

1. Um formato unico e validacao automatica de todos os modelos.
2. ID estavel para modelo, elemento, pergunta e marco.
3. Versao explicita do modelo e datas de vigencia quando necessario.
4. Um servico no servidor que carrega e valida o modelo oficial.
5. API que recebe identificadores e respostas; o servidor escolhe os textos oficiais e verifica itens faltantes.
6. Registro do modelo, versao e copia das perguntas em cada checklist, preservando os historicos existentes.

Se a equipe precisar editar perguntas pela interface, aprovar alteracoes ou publicar versoes sem deploy, o catalogo pode evoluir para tabelas de modelos e versoes. Os JSON atuais podem servir como carga inicial. Isso deve ser feito separadamente, sem substituir textos e respostas dos checklists existentes.

Nesta etapa, o catalogo nao foi migrado nem reescrito. Os tres modelos vazios e a padronizacao dos identificadores permanecem como pendencias documentadas.
