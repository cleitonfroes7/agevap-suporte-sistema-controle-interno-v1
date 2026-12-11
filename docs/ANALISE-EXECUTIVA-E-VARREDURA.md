# Análise executiva e varredura — 09/12/2026

## Contexto e fonte

O foco final definido é conformidade, não conformidade, categorias de erro, **área e contrato de gestão**, junto do tempo por fase. Área significa gerência/diretoria; competências referenciam contratos de gestão. Não foi inferido comitê.

O MySQL foi consultado em transação somente leitura, sem comandos Docker. A conferência visual e HTTP usa uma cópia isolada das tabelas de negócio em SQLite. As contas da prévia são fictícias: usuários, senhas, justificativas e textos livres da base em uso não foram copiados.

## Retrato da base consultada

| Medida | Resultado |
| --- | --- |
| Checklists | 232: 116 concluídos e 116 em preenchimento. |
| Conformes | 8.347 de 8.698 itens avaliados: 95,96%. |
| NC | 351 de 8.698 itens avaliados: 4,04%. |
| Não se aplica | 2.008, fora do denominador da conformidade. |
| Sem resposta reconhecida | 234 de 10.940 itens; cobertura de resposta de 97,86%, incluindo NA. |
| Checklists com NC | 131; essa contagem difere da quantidade de itens NC. |
| Área não informada | 128 checklists concentram 227 das 351 NC. Permanecem separados das áreas identificadas. |
| Categorias prioritárias | Inconsistência de informações, ausência de evidências e atualização documental somam 278 NC: 79,2%. |
| Tempos | 228 checklists têm janela válida. Há 38 marcos sem duração válida segundo os critérios do painel. |

São resultados da consulta, não valores fixados no código. Cobertura alta das respostas não comprova conclusão: metade dos checklists permanece em preenchimento.

## Métricas escolhidas

1. **Conformidade e taxa NC:** conformes + NC formam a base. NA e respostas em branco não são acerto nem erro. O princípio de proporção é fundamentado pelo [NIST](https://www.itl.nist.gov/div898/handbook/pmc/section3/pmc332.htm).
2. **Volume e incidência:** separar itens NC e checklists distintos com NC evita contar uma avaliação com dez apontamentos como dez checklists. Quantidade, taxa e denominador aparecem juntos.
3. **Área, contrato, modalidade e tipo:** localizam concentração e permitem comparações dentro de contextos semelhantes. Não foi criado um placar de “melhor área”: volume, complexidade e situação do checklist afetam a leitura. O filtro “Somente concluídos” exclui respostas parciais.
4. **Categorias por quantidade e percentual acumulado:** identificam o que investigar primeiro, seguindo a aplicação de frequência por categoria da [ASQ sobre Pareto](https://asq.org/quality-resources/pareto). Não se pressupõe a regra 80/20, nem que frequência represente gravidade.
5. **Mediana, média e P90 por fase:** descrevem o centro e a cauda dos tempos, com número de medições. Zero dia é válido; datas invertidas ou inválidas são excluídas.
6. **Qualidade × tempo:** compara checklists avaliados com e sem NC. Indica associação, sem afirmar a causa: o banco liga os marcos ao checklist, mas não cada item NC a um marco específico.
7. **Cobertura da avaliação:** total → com avaliação aplicável → concluídos avaliados → concluídos sem NC. Confirmar ajustes não reclassifica automaticamente uma resposta NC como conforme.

Não foram usados pesos de gravidade, índice composto, SLA de atraso ou reincidência por pergunta: não há definição estável desses critérios no cadastro. Também não se infere data de conclusão pela criação do checklist.

## Relações e animações

- **Sankey:** níveis configuráveis. O padrão de qualidade é diretoria/entidade → modalidade → conforme/NC → ajustes → área → categoria da NC. Leituras de NC e tempo terminam em categoria e fase, respectivamente.
- **Cordas:** área ou modalidade ligadas a categoria NC, resultado da resposta ou fase. A unidade muda explicitamente entre itens, checklists e dias de fase.
- **Funil:** na leitura de cobertura, os grupos são subconjuntos reais e a largura acompanha a quantidade. Distribuições alternativas permanecem identificadas como ilustrativas.
- **Comparações:** tabelas de áreas/contratos, categorias em ordem de concentração, tempos por fase e checklists selecionados.

Um checklist pode atender a vários contratos. Cada contrato conta seus checklists distintos, mas as linhas **não são aditivas**. O filtro usa o código exato, separando INEA 069/22 de INEA 069/22-TRANSP. Não há rateio financeiro ou divisão artificial das NC entre contratos.

As bolinhas foram substituídas por etiquetas como “35 NC”, “790 conformes” e “120 d”. Elas mostram o total da ligação; cada passagem não significa um novo evento. Há limites de etiquetas simultâneas, pausa e respeito a movimento reduzido. NC continuam representadas quando existem muito mais conformes. A clareza dessa escolha segue os [princípios de visualização da ONS](https://service-manual.ons.gov.uk/data-visualisation/guidance/principles).

## Erros corrigidos

| Achado | Correção |
| --- | --- |
| Usuários ainda usavam tabela e fonte antigas. | Padrão compartilhado SGQ/PCA, com tema claro/escuro, cabeçalho neutro e escala comum. |
| Animações não informavam quantidade/unidade. | Etiquetas numéricas, totais fixos e legenda do significado. |
| Filtro por substring misturava contrato-base e TRANSP. | Correspondência exata nos três dashboards. |
| Datas inválidas aproveitavam duração antiga. | Critério compartilhado de duração; datas inválidas/invertidas são excluídas. |
| Conclusão aceitava marco invertido com duração zero. | Validação do intervalo antes da conclusão, coberta por teste. |
| Cronoanálise chamava checklists de processos. | Contagens separadas e rótulo “Checklists com tempo” na base da duração. |
| Pequenos gráficos de tempo tinham listas numéricas fixas. | Séries mensais reais; gargalo sem histórico próprio fica oculto. |
| Eixo da conformidade começava em 90% e escondia resultados inferiores. | Escala de 0 a 100%. |
| Radar usava média simples das taxas mensais. | Taxa ponderada pelo total de conformes e avaliados. |
| Normalização de categoria removia letras em vez de acentos. | Expressão corrigida e teste de regressão. |
| Troca rápida de modelo podia renderizar uma requisição anterior. | Controle da requisição atual e bloqueio de salvamento até carregar modelo válido. |
| Três modelos de inexigibilidade vazios. | Opções sinalizadas como não publicadas; a tela não salva sem perguntas válidas. Nenhuma pergunta foi inventada. |

## Verificação e limites

Foram conferidos serviços, persistência, controladores e permissões dos fluxos envolvidos, JavaScript, modelos JSON e as 12 telas principais. Sete endpoints principais, filtros, recortes vazios e erros de período foram verificados na prévia. Sem login, a API executiva retorna 401; acessar outro usuário sem perfil administrador retorna 403. A listagem de usuários para um perfil não administrador contém apenas o próprio usuário e nunca senha.

Passaram 42 testes .NET e 16 testes Node. A checagem de sintaxe também passou nos 12 arquivos JavaScript estáticos e em 20 scripts renderizados nas 12 telas verificadas. Os testes ficam em `tests/ControleInterno.Tests` e `tests/executivo_graphs.test.cjs`. A varredura não equivale a um teste de invasão completo. Nenhuma conta ou registro da base real foi alterado.

## Pendências de conteúdo e cadastro

- Revisar/publicar as perguntas dos três modelos de inexigibilidade.
- Completar as áreas dos processos associados aos 128 checklists sem área; a origem não pode ser determinada automaticamente.
- Revisar os marcos sinalizados como sem duração válida pelo documento de origem.
- Evoluir para IDs e versões oficiais de perguntas e validação do catálogo no servidor. O formato atual copia os textos e limita comparar versões ou afirmar reincidência da mesma pergunta.
- A atualização do Docker fica com o usuário. Estas alterações não exigem migração de banco.

## Revisão de clareza e densidade das telas

O pedido seguinte foi aproximar o tamanho atual em 80% do navegador ao padrão de 100%, além de reduzir redundância e informação inconsistente.

- **Escala desta revisão:** foi aplicada escala CSS de 0,8 em desktop. Na revisão posterior de uniformização com o SGQ, passou a 0,9, conforme detalhado ao final deste documento. A área útil e a altura do menu acompanham a escala. Em janelas de até 992 px, o layout mantém escala normal e controles maiores; a impressão usa escala normal. O usuário pode continuar aumentando o zoom do navegador. A referência técnica é a [documentação do `zoom` CSS na MDN](https://developer.mozilla.org/en-US/docs/Web/CSS/Reference/Properties/zoom).
- **Interação:** menus, arraste, dicas e ligações dos diagramas passam a converter coordenadas visuais e de layout. A escala interna do organograma também é considerada. Há testes de geometria para escalas combinadas.
- **Navegação:** o título principal fica no cabeçalho comum. Foram retirados os rodapés que repetiam título e descrição, os cartões decorativos de “3 perfis / 4 marcas / 1 base” e os números “1 / 100%” em Meu Perfil. Os formulários e ações permanecem disponíveis.
- **Dashboard CI:** foram removidas séries numéricas fixas dos pequenos gráficos; a teia que repetia a taxa de conformidade em eixos diferentes; a meta fixa de 98% sem cadastro; as contagens e tempos estimados de ações abertas/concluídas; e os blocos que chamavam frequência de categorias de reincidência ou gravidade. Permanecem taxas, quantidades, evolução mensal, modalidade e categorias reais. A leitura do recorte informa a base em vez de atribuir faixas arbitrárias de desempenho.
- **Cronoanálise:** textos distinguem janela registrada, tempo por fase e P90. A base é “checklists com tempo”, independente de conclusão. Sem base, o tempo aparece como ausente, sem representar zero dia medido. Foram retirados cabeçalhos e explicações estáticas repetidos; tempo alto não é rotulado como atraso sem referência de prazo.
- **Executivo:** a introdução e os textos iniciais acompanham a relação padrão conforme/NC → área. O texto de P90 foi corrigido. As notas sobre base, filtros e significado das etiquetas continuam disponíveis.
- **Organograma e Fluxo Árvore:** textos curtos orientam a seleção. Foram removidos o selo de “seguro para testes” e propostas de “próxima fase” que misturavam funções disponíveis e ideias futuras. A manutenção do Organograma continua exclusiva do administrador.
- **Relatórios:** a tela tinha um segundo documento HTML/menu, dois rodapés de 2024, imagem provisória e link `/manualApp` inexistente. Agora usa o mesmo layout, tabela e controle de acesso, com atalho em Análise. Os filtros ganharam rótulos e “Todas as modalidades” substitui o rótulo incorreto de processos.
- **Terminologia e suporte:** “Contratos de gestão / fontes” substitui “Competências” nos rótulos dos cadastros/listagens, preservando nomes e valores dos campos armazenados. O Guia foi atualizado e a página de erro traz mensagem em português e código de atendimento, sem instruções de desenvolvimento.

A revisão é visual e de apresentação dos indicadores. Nenhum registro foi apagado ou alterado no banco em uso e não houve mudança de perfis. A conferência usa a prévia isolada e contas fictícias.

Validação desta revisão: 58 testes .NET e 20 testes Node aprovados; 16 telas retornaram 200 na prévia; 13 scripts estáticos e 27 scripts renderizados passaram na checagem de sintaxe. A escala em 100% do navegador e a janela de cadastro foram conferidas visualmente. Exportação PDF e dispositivos físicos móveis não foram revalidados nesta etapa.

## Sankey configurável e destino das relações

A solicitação seguinte colocou fase e categoria no último nível dos padrões e acrescentou a escolha do conteúdo de cada coluna, de 2 a 6 níveis. A entidade foi dispensada pelo usuário nesta etapa. O detalhe das combinações está em [Configuração dos níveis do Sankey](DASHBOARD-EXECUTIVO.md#configuração-dos-níveis-do-sankey).

Ajustes confirmados foram separados do resultado do item. No fluxo de conformidade, a base conforme permanece conforme e a base NC mantém suas categorias e a confirmação de ajustes do checklist. Os caminhos guardam todos os níveis anteriores, evitando que seleções em nós compartilhados combinem registros de origens diferentes. Não foi inventado vínculo entre uma categoria de NC e uma fase temporal.

Validação: 58 testes .NET e 27 testes Node, incluindo conservação das quantidades em cinco níveis, configurações de dois a seis níveis, confirmação sem reclassificação das NC e seleção de caminhos longos.

Na prévia, 12 configurações foram conciliadas contra a cópia da base: 8.347 conformes + 351 NC, 232 checklists e 12.063 dias de fase. No navegador foram conferidos os padrões de quatro/cinco níveis, os seletores de dois/seis níveis, troca de posição, persistência após recarregar e categoria/fase no destino. Nenhum dado ou contêiner em uso foi alterado.

## Diretoria e entidade pela hierarquia do Organograma

Na revisão seguinte, a hierarquia permitiu acrescentar o nível “Diretoria / entidade” antes das demais dimensões. As 36 unidades estruturais foram centralizadas em um catálogo usado pela página do Organograma e pelo serviço executivo. Todas as 26 áreas oficiais têm vínculo nesse catálogo.

| Área ou ramo | Diretoria / vínculo superior | Entidade explícita |
| --- | --- | --- |
| CEIVAP, CBHs, Guandu-BIG, BG, PS1/PS2 | Diretoria de Gestão | AGEVAP |
| Atendimento aos Comitês — AGEDOCE | Diretoria de Gestão | AGEDOCE |
| Atendimento aos Comitês — AGEGRANDE | Diretoria de Gestão | AGEGRANDE |
| Fundos e Recursos Hídricos; Fundos Ambientais | Diretoria de Gestão | AGEGOIÁS |
| Administrativa; Financeira | Diretoria Administrativo-Financeira | Não identificada no ramo |
| Obras; Projetos; Meio Ambiente; Recursos Hídricos | Diretoria de Obras, Projetos e Estudos | Não identificada no ramo |
| DIPLAE; Planejamento; Ações Estratégicas | Diretoria de Planejamento e Ações Estratégicas | Não identificada no ramo |
| Comunicação | Presidência | Não identificada no ramo |

As diretorias selecionadas como área permanecem áreas diretas, inclusive DIPLAE. A resolução sobe pela árvore e não desloca registros para gerências planejadas. Áreas ausentes/desconhecidas não recebem vínculo por suposição. A entidade só é usada nos ramos regionais identificados; não é inferida da conta do usuário nem do contrato.

O Sankey oferece o nível combinado e os campos de diretoria e entidade separados. Os padrões têm cinco/seis níveis e preservam fase/categoria no destino. Não há alteração de esquema ou atualização de registros no banco para essa relação.

Verificação desta relação: 83 testes .NET e 29 testes Node aprovados. As 36 unidades estruturais renderizadas foram comparadas com o conteúdo anterior, sem diferenças de nomes, vínculos, descrições ou situação de implantação. A API executiva e os quatro padrões do Sankey preservaram os totais da cópia da base. O checklist da DIPLAE ficou na própria diretoria; os 128 checklists sem área permaneceram sem diretoria identificada. A conferência final desta etapa foi por API/testes; a tentativa de navegação recebeu bloqueio por entrada manual na janela em uso.

## Filtros por campos de lista no Sankey

O Sankey ganhou um painel retrátil com seleção de campo, busca, múltiplos valores e etiquetas removíveis. A lista tem altura limitada, rolagem interna e abre acima do controle quando falta espaço abaixo. Há navegação por teclado, fechamento por Escape e limpeza por campo ou medida. As escolhas ficam salvas por medida no navegador.

As opções respeitam a unidade analisada: categoria filtra os itens correspondentes; fase filtra as durações daquela fase. Campos diferentes são combinados, e valores do mesmo campo são alternativas. Também estão disponíveis diretoria, entidade explícita, área, modalidade, tipo, situação, ajustes, contrato e resultado/incidência do checklist, conforme a medida. Não se criou vínculo entre categoria e fase. As faixas selecionadas usam o mesmo recorte do gráfico, preservando os totais.

O recorte adicional vale apenas para o Sankey e é identificado junto aos controles. Indicadores, tabelas e demais visualizações continuam vinculados aos filtros principais. Não houve alteração de API, esquema ou registros do banco.

Na prévia isolada, a categoria “Atualizacao documental” resultou em 45 itens em 42 checklists. A fase “Abertura do Processo - itens 1, 2 e 3” somou 1.104 dias em 40 checklists; combinada com Ato Convocatório, 809 dias em 17 checklists; acrescentando Dispensa, 877 dias em 22 checklists. A busca, seleção múltipla, combinação de campos, fechamento por Escape e limpeza foram conferidos no navegador. Os 351 itens NC do indicador principal permaneceram no recorte geral.

Validação automatizada: 83 testes .NET e 38 testes Node, incluindo nove novos casos de filtragem, conservação de quantidades, contratos múltiplos, opções por recorte, busca e realce de seleções.

## Relatório de acompanhamento das contratações

A tela de relatórios passou a reunir a síntese executiva, a análise das NC e a cronoanálise. Reutiliza as métricas do executivo e mostra processos distintos, checklists, bases de taxas, confirmações de ajustes, categorias, áreas, contratos e tempos por fase. O acompanhamento por processo agrega seus checklists, sem somar fases sobrepostas. A documentação completa está em [Relatórios de acompanhamento](RELATORIOS.md).

O PDF deixou de ser uma captura da tela: agora usa o mesmo documento Razor da prévia, com quatro logos locais, texto selecionável, tabelas paginadas e numeração. Não há dependência de CDN para o documento. A identidade do emitente é separada do recorte dos dados.

Na prévia isolada, os totais de 145 processos, 232 checklists, 351 NC e mediana de 53,5 dias coincidiram com o executivo. O PDF foi gerado e revisado visualmente em três páginas. A conferência de UI recebeu bloqueio por entrada manual na janela; a geração foi validada por HTTP, testes e inspeção do PDF. Nenhum banco ou container em uso foi alterado. Esta entrega não exige migração de esquema.

## Comparação com a produção e recomposição dos gráficos do CI

A consulta visual autenticada em `https://ci.agevap.org.br/`, sem alteração de registros, confirmou que a revisão de densidade havia retirado quatro gráficos pequenos dos indicadores, a teia, a distribuição por categoria e o gráfico denominado recorrência. Também haviam saído as listas duplicadas de prioridades e o quadro de estimativas de ações. A ausência desses blocos era resultado da revisão, não perda de dados.

O CI voltou a ter 11 gráficos, preservando o tema atual:

| Componente | Dados e significado atuais |
| --- | --- |
| Quatro gráficos nos indicadores | Checklists, itens avaliados e NC por mês; indicador radial da taxa real de conformidade. Sem séries numéricas fixas. |
| Teia | Cinco eixos fixos do modelo de indicadores; a revisão seguinte detalha os cálculos e a referência visual. A quantidade de modalidades não altera sua geometria. |
| Distribuição por categoria | Todas as categorias de NC, com nome, quantidade e percentual em lista própria. Não há agrupamento anônimo. |
| Incidência de NC | Checklists distintos com e sem NC entre avaliações com respostas conformes/NC. Não atribui primeira, segunda ou terceira ocorrência às categorias. |
| Situação dos ajustes | Checklists com NC, com/sem confirmação e percentual com confirmação. Não estima quantidade de ações, eficácia ou tempo de correção. |

A tabela de priorização permanece. O Pareto usa a participação no total do recorte: na cópia de validação, as dez categorias representam 96,85%, sem ser forçadas a 100%. A API mantém os campos anteriores e acrescenta contagens de checklists e total de NC do recorte; não há novas tabelas ou colunas.

Também foram corrigidos renderização duplicada, início bloqueado por falha nas opções dos filtros, gráficos em abas ocultas, reaproveitamento de séries antigas em recortes vazios e respostas antigas sobrescrevendo o filtro atual. Falhas na biblioteca de gráficos não transformam quantidades válidas em zero.

Validação: 98 testes .NET e 46 Node. A conferência no navegador confirmou os gráficos das duas abas, os donuts e confirmações, o recorte Dispensa (32 checklists e 67 NC), a troca da teia por barras ao filtrar uma modalidade e o tratamento de um recorte sem registros. A cópia de validação contém 232 checklists; a produção consultada contém uma base mais recente e foi usada como referência visual, sem copiar ou modificar seus registros.

## Teia, categorias completas e uniformização com o SGQ

A comparação visual autenticada com `https://sgq.agevap.org.br/` e seu PCA foi feita apenas para leitura. O Controle Interno passou a usar a mesma base tipográfica de 13 px, escala desktop de 0,9, sidebar de 236 px (72 px recolhido), Inter Tight no conteúdo, Bricolage Grotesque nos títulos e JetBrains Mono nos cabeçalhos de tabelas. Logo, espaçamentos, grupos retráteis e perfil do cabeçalho seguem o template. As quatro logos transparentes do SGQ foram copiadas para `wwwroot/static/brand/`; o filtro branco fica restrito ao sidebar, preservando as logos coloridas dos relatórios.

A teia mantém cinco eixos: Taxa real, Conformes, Controle de NC, Cobertura mensal e Resultado global. A taxa usa a soma dos conformes dividida pela base avaliada, sem média simples de percentuais mensais. Controle de NC é o complemento da incidência de NC nessa mesma base. Como no modelo original, quatro eixos expressam a mesma proporção por perspectivas equivalentes; não representam quatro medições independentes. Cobertura mensal é a média de itens avaliados nos meses retornados dividida pelo maior volume mensal; não é cobertura de respostas. A série comparativa de 98% (100% na cobertura mensal) é identificada como **referência visual do modelo**, sem ser apresentada como meta institucional cadastrada. Mesmo com uma única modalidade, o gráfico mantém cinco eixos.

A distribuição consulta `/api/top-categorias-nao-conformidades?todas=true`. O comportamento anterior da API, limitado ao top solicitado, continua disponível para o Pareto e outros consumidores. Todas as categorias aparecem no donut e numa lista com nome completo, quantidade de itens NC e participação no total. A lista possui rolagem interna e se empilha sob o gráfico em telas menores. Os rótulos foram retirados das fatias para evitar sobreposição e sombras; não há mais uma fatia “Demais categorias” sem identificação. Na cópia isolada, as 15 categorias somam exatamente 351 NC.

Validação desta revisão: 99 testes .NET e 47 Node aprovados, compilação sem avisos ou erros, oito telas e quatro logos respondendo HTTP 200. A conferência no navegador incluiu teia, categorias, tabelas de processos/checklists, sidebar expandido/recolhido e modos claro/escuro. A prévia utilizou cópia isolada da base. Não houve execução de Docker, mudança no esquema ou alteração de registros em produção.
