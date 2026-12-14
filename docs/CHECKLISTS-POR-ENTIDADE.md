# Checklists por entidade

O processo tem uma entidade opcional para compatibilidade com registros antigos.
Na criação de um checklist a entidade deve ser confirmada. O sistema usa a
entidade já registrada no processo, quando houver. O vínculo da área no
organograma apenas sugere uma entidade para processos ainda sem classificação.
A empresa da conta do usuário não escolhe o modelo.

Ao salvar o primeiro checklist de um processo ainda sem entidade, a entidade
confirmada também é registrada no processo. O checklist guarda sua própria
entidade e versão. Uma alteração posterior da entidade do processo não muda
os checklists antigos. O servidor valida a composição do Ato Convocatório P2,
incluindo a sequência das perguntas e os marcos de cronoanálise.

## AGEDOCE — Ato Convocatório P2

O modelo comum continua em `wwwroot/static/perguntas_ato2.json`. O servidor
aplica `complementos_agedoce_ato2.json` exclusivamente aos novos checklists
da AGEDOCE. AGEVAP e AGEGRANDE usam a base comum.

- Itens 29 a 31: jornais, diários oficiais, sites AGEDOCE/CBHs, PNCP e e-mail.
- Seção 31A: impugnações, pedidos de esclarecimentos e publicações das respostas.
- Seção 31B: elaboração, assinatura, divulgação das erratas e edital alterado.
- Item 32: documentos de realização do certame, com um ou mais NUPs por pergunta.
- Outros apontamentos permanece como última pergunta de cada seção que o possui.

As condições de fonte e valor nas publicações reproduzem as orientações
fornecidas para este modelo. A aplicabilidade é avaliada pelo responsável:
itens e etapas sem ocorrência podem ser classificados como Não se aplica.
Não há inferência automática de fonte, valor ou normativo do contrato.
A ordem proposta de preços / proposta técnica / habilitação segue a imagem
fornecida; a tela orienta a conferir o normativo do contrato. Outras ordens
dependem de configuração específica, ainda não cadastrada.

Os campos de NUP por pergunta aceitam até 1000 caracteres; vários NUPs podem
ser separados por ponto e vírgula ou quebra de linha. Eles são preservados
na edição e aparecem junto da pergunta na impressão e no PDF do checklist,
inclusive para documentos conformes. Um NUP por pergunta pode servir de
referência ao elemento quando seu NUP geral estiver vazio.

## Preservação e publicação

Nenhum checklist existente recebe perguntas novas automaticamente. A edição
carrega os registros salvos, sem reconstruir o modelo. Metadados antigos
permanecem NULL. Entidade e versão do checklist não são trocadas pela edição.

A estrutura acrescenta somente quatro colunas opcionais: `processo.entidade`,
`checklist.entidade`, `checklist.modelo_versao` e `item.nup`. A migration
`20261214140000_ChecklistEntidadeENup` atende ambientes com histórico EF
alinhado. Em produção, com ApplyMigrations=false, a rotina de compatibilidade
existente verifica cada coluna e adiciona somente as ausentes. A reversão
automática dessa migration é bloqueada para preservar os metadados gravados.

Não habilitar migrations automáticas no Dokploy para publicar esta mudança:
o histórico antigo continua exigindo conferência separada. Não importar a
base local para produção. Não foi acrescentado um script SQL manual.
Os comandos de Git, Docker e a implantação são executados pelo usuário.
