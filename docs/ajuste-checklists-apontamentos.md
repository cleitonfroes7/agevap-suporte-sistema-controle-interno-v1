# Perguntas e categorias dos apontamentos

## Outros apontamentos

Todos os modelos usam os formulários compartilhados de criação e edição. Ao selecionar “Não conforme” em “Outros apontamentos”, cada bloco apresenta descrição e categoria próprias. O botão “Adicionar apontamento” inclui outro bloco; os adicionais podem ser removidos.

Cada apontamento é salvo como um registro de não conformidade independente na tabela `item`. O primeiro mantém o ID da pergunta original; os demais referenciam esse primeiro registro por `apontamento_origem_id`. Essa coluna anulável, seu índice e sua chave estrangeira são criados pela migração `20261211130000_ApontamentosIndividuais` ou pela rotina de compatibilidade.

A edição agrupa os apontamentos sob a pergunta de origem e preserva os IDs. Não são criadas cópias a cada salvamento. A descrição e a categoria de cada apontamento são obrigatórias para concluir; rascunhos podem conter pendências. Alterar a classificação da pergunta para Conforme/Não se aplica remove seus apontamentos adicionais.

Os indicadores existentes contam cada apontamento como um registro NC, na respectiva categoria. Dois apontamentos da mesma pergunta geram dois registros NC e continuam pertencendo a um único checklist. A quantidade de registros avaliados também passa a incluir esses registros adicionais, mantendo a mesma base da taxa de conformidade. As categorias aparecem nos detalhes e no registro NC do PDF.

Textos antigos que juntavam várias observações com marcadores são mantidos como um único bloco, com a categoria originalmente salva. Não há tentativa de inferir a categoria de cada trecho. O usuário pode revisar o bloco e separar as observações manualmente.

## Modelos atualizados

As alterações de perguntas aplicam-se aos novos checklists. Checklists já salvos mantêm suas perguntas e respostas históricas; respostas antigas não são reaproveitadas para perguntas de significado diferente. A funcionalidade de apontamentos individuais está disponível também na edição dos existentes.

Foram atualizados os modelos Ato Convocatório P1 e Pedido de Cotação/Dispensa P1, por conteúdo equivalente:

- “O código do item está correto?” foi substituído por “A revisão do documento utilizado corresponde à vigente no SGQ?”.
- O alinhamento ao Plano de Contratações Anual foi retirado do Termo de Referência e incluído no final do DFD, antes de Outros apontamentos.
- O ETP F-0262 recebeu a pergunta sobre a anexação do relatório CATMAS, antes de Outros apontamentos.
- Propostas comerciais: assinatura foi incluída entre as informações do fornecedor.
- A comparação dos itens e quantidades da pesquisa passou a usar o TdR.
- A referência de preços passou a perguntar pelo prazo máximo de um ano, conforme solicitado.

As seções de Termo de Referência dos quatro modelos que as contêm (incluindo Consulta e Seleção AGEGOIÁS P1) receberam, ao final e antes de Outros apontamentos:

1. Especificação dos produtos e serviços.
2. Obrigações da contratada.
3. Obrigações da contratante.
4. Código CATMAS.
5. Fonte dos recursos.
6. Condições de garantia da proposta e garantia comercial.
7. Relação de apêndices.
8. Legislação aplicável.
9. Coerência do quantitativo do TdR com o ETP.

As perguntas das seções alteradas foram renumeradas em sequência. Os arquivos publicados foram verificados para detectar perguntas equivalentes independentemente do número. Modelos sem essas seções permanecem com seu conteúdo original.

## Atualização

Os arquivos foram preparados somente no Controle Interno. Nenhum contêiner ou banco em uso foi alterado; nenhum commit ou push foi feito.

O usuário executa no diretório do projeto:

```powershell
docker compose up -d --build web
```

As configurações atuais aplicam migrações e compatibilidade ao iniciar a versão atualizada. Não é necessário remover volumes ou recriar o banco.

Validação local: 117 testes .NET com SQLite em memória e 53 testes Node aprovados. Uma checagem adicional no Chromium, com os scripts reais e respostas de API simuladas, confirmou criação, edição, adição e remoção dos apontamentos, categorias independentes e preservação dos IDs, sem erros de JavaScript. Essa checagem não acessou os apps ou bancos em uso.
