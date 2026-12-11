# Checklists: orçamento, análise jurídica e impressão

Os modelos detalhados foram revisados por seção, independentemente do número do item. As inclusões ficam depois das perguntas existentes e antes de “Outros apontamentos”, quando essa pergunta existe. Nas seções sem Outros apontamentos, as inclusões ficam no final. A numeração das seções alteradas permanece sequencial.

## Perguntas incluídas

- Planilha Orçamentária / Quadro Comparativo: “A data da tabela de referência está informada?”. Incluída em cinco seções, incluindo o quadro comparativo do Pedido de Cotação/Dispensa P2.
- Solicitação de Disponibilidade de Dotação Orçamentária: “O valor solicitado corresponde à composição do valor máximo estimado para contratação?” e “O documento está assinado por todos?”. Incluídas nas quatro seções equivalentes.
- Informação Quanto à Disponibilidade de Dotação Orçamentária: as duas perguntas acima e “O valor dotado está compatível com a rubrica do PCA, POA ou PAP?”. Incluídas nas quatro seções equivalentes. A solicitação e a informação/resposta continuam como documentos separados.
- Análise Jurídica: conferência do número do processo, número do instrumento jurídico, objeto e assinatura. Incluídas nas quatro seções de Análise Jurídica do Ato Convocatório/Pedido de Cotação/Dispensa, P1 e P2, e nas duas seções equivalentes de Análise de Conformidade Processual e Jurídica dos modelos AGEGOIÁS. As seções distintas de devolutivas e análise complementar não foram alteradas.

Foram atualizados seis modelos: Ato Convocatório P1/P2, Pedido de Cotação/Dispensa P1/P2 e Consulta/Seleção AGEGOIÁS P1. A versão de conteúdo desses arquivos passou a `2026-12-11.2`.

As inclusões são perguntas de conferência que utilizam Conforme, Não conforme e Não se aplica, seguindo o formulário existente. Não são novos campos de identificação do processo nem alteram documentos salvos.

## Impressão e PDF

O bloco final “Manifestação da Assessoria Jurídica” e seu texto automático foram removidos do PDF do servidor e das versões de impressão no navegador. O sumário deixou de anunciar essa manifestação. Permanecem o parecer do Controle Interno, responsável/data da emissão, documentos da Análise Jurídica, respostas, não conformidades, categorias e apontamentos efetivamente registrados no checklist.

## Histórico e atualização

As perguntas adicionadas valem para novos checklists; as perguntas e respostas dos checklists já salvos são preservadas. A remoção do bloco automático aplica-se também à impressão dos existentes. Não há migração de banco para esta alteração e nenhum banco ou contêiner em uso foi modificado.

Para atualizar o Docker local, o usuário executa:

```powershell
docker compose up -d --build web
```

Validação: 120 testes .NET aprovados, incluindo o HTML usado pelo PDF com respostas conformes, NC e pendentes; testes Node dos modelos e dos fluxos de impressão pela listagem e pelo detalhe.
