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

O modelo comum continua em `wwwroot/static/perguntas_ato2.json`. Os novos
checklists da AGEDOCE usam o modelo completo e exclusivo
`wwwroot/static/perguntas_agedoce_ato2.json`, versão `2026-12-14-agedoce-ato-v2`.
AGEVAP e AGEGRANDE mantêm o modelo comum e sua numeração.

Cada documento com NUP próprio é um item inteiro, com data e NUP no cabeçalho.
As perguntas de conferência e Outros apontamentos são subitens desse documento.
Não existem mais seções 31A/31B nos novos checklists da AGEDOCE.

| Marco | Etapa | Itens da Parte 2 AGEDOCE |
| --- | --- | --- |
| 1 | Resposta do Controle Interno | 24 a 26 |
| 2 | Edital do Ato Convocatório | 27 |
| 3 | Publicação e divulgação | 28 a 35 |
| 4 | Impugnações e esclarecimentos | 36 a 38 |
| 5 | Erratas e alteração do ato | 39 a 45 |
| 6 | Documentação e realização do certame | 46 a 55 |
| 7 | Resultado, planejamento, análise jurídica e envio ao CI | 56 a 59 |

Os documentos do certame têm itens próprios: 46 protocolo, 47 credenciamento,
48 proposta de preços, 49 proposta técnica, 50 habilitação, 51 folha de presença,
52 ata da sessão, 53 publicação da ata e 54 envio da ata. O item 55 mantém a
conferência geral, rubricas e inclusão da documentação no processo.
Outros apontamentos continua como última pergunta de cada item que o possui.

A Parte 3 da AGEDOCE continua do item 60 ao 88, usando as perguntas da base
comum com prefixos renumerados e referências correspondentes em seus marcos.
As Partes 3 de AGEVAP e AGEGRANDE continuam começando no item 37.

O posicionamento dos marcos reconhece tanto `item` quanto `itens`, além de
intervalos. Isso corrige os marcos 2 e 4 do modelo comum, que antes apareciam
no fim do formulário por conterem uma referência no singular.

As condições de fonte e valor nas publicações reproduzem as orientações
fornecidas para este modelo. A aplicabilidade é avaliada pelo responsável:
itens e etapas sem ocorrência podem ser classificados como Não se aplica.
Não há inferência automática de fonte, valor ou normativo do contrato.
A ordem proposta de preços / proposta técnica / habilitação segue a imagem
fornecida; a tela orienta a conferir o normativo do contrato. Outras ordens
dependem de configuração específica, ainda não cadastrada.

No novo fluxo da AGEDOCE, o NUP é gravado em `elemento.nup`, um registro por
documento. O servidor recusa NUP em subitens desse fluxo. O cadastro, a edição,
a reabertura e a impressão utilizam o mesmo vínculo entre documento e NUP.
`item.nup` permanece apenas para compatibilidade com versões anteriores;
seus dados antigos continuam disponíveis e não são convertidos automaticamente.

## Preservação e publicação

Nenhum checklist existente recebe perguntas novas automaticamente. A edição
carrega os registros salvos, sem reconstruir o modelo. Metadados antigos
permanecem NULL. Entidade e versão do checklist não são trocadas pela edição.

A implementação anterior acrescenta quatro colunas opcionais: `processo.entidade`,
`checklist.entidade`, `checklist.modelo_versao` e `item.nup`. A migration
`20261214140000_ChecklistEntidadeENup` atende ambientes com histórico EF
alinhado. Em produção, com ApplyMigrations=false, a rotina de compatibilidade
existente verifica cada coluna e adiciona somente as ausentes. A reversão
automática dessa migration é bloqueada para preservar os metadados gravados.
Esta revisão da numeração e dos marcos não acrescenta colunas nem migrations.
Foram testados cadastro, edição e reabertura em MySQL local isolado, com dados
sintéticos, incluindo NUP por documento, sete marcos e continuidade na Parte 3.

Não habilitar migrations automáticas no Dokploy para publicar esta mudança:
o histórico antigo continua exigindo conferência separada. Não importar a
base local para produção. Não foi acrescentado um script SQL manual.
Os comandos de Git, Docker e a implantação são executados pelo usuário.
