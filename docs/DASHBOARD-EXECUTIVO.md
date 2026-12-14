# Dashboard Executivo

Acesso exclusivo ao perfil `USER_ADM`. A restrição também se aplica à página por endereço direto e à API `/api/dashboard/executivo`.

A análise das relações, os resultados da base e a varredura de erros estão em [Análise executiva e varredura](ANALISE-EXECUTIVA-E-VARREDURA.md).

Disponível em `/DASHBOARD-EXECUTIVO`, no grupo **Administração**. Os dashboards Análise CI e Cronoanálise continuam nas rotas anteriores. A referência visual atual é o template compartilhado do SGQ/PCA em `APP-SGQ-NOVO`.

## Dados e métricas

O checklist liga as duas fontes: os itens de análise (`item`) e os marcos temporais (`crono_analise`). A área vem do processo; a modalidade vem do checklist. Não são importados valores financeiros do PCA.

| Indicador | Regra |
| --- | --- |
| Checklists | Quantidade de avaliações no recorte, com processos distintos informados separadamente. |
| Itens NC | Quantidade de respostas `nao_conforme`, mesmo quando há confirmação de ajustes. |
| Taxa NC | Itens NC ÷ (conformes + NC). Respostas em branco e “não se aplica” ficam fora da base. Sem avaliação aplicável, a taxa é ausente. |
| Conformidade | Itens conformes ÷ (conformes + NC), com quantidade e base explícitas. |
| Cobertura de respostas | (Conformes + NC + NA) ÷ total de itens. Não representa conclusão da avaliação. |
| Checklists com NC | Checklists distintos com pelo menos um item NC. |
| Pendências | Checklists com NC sem confirmação registrada de ajustes, inclusive avaliações em preenchimento. |
| Tempo do checklist | Janela do primeiro início ao último fim válidos dos marcos, em dias corridos. Fases sobrepostas não são somadas. Representa a janela registrada; não comprova conclusão do processo. |
| Tempo por fase | Diferença entre as datas válidas; sem um par válido de datas, admite duração informada entre 0 e 3.650 dias. Intervalos invertidos são excluídos, mesmo que exista duração antiga preenchida. |
| Mediana / P90 | Percentis calculados por interpolação linear, com a quantidade de medições visível. Zero dia é uma medição válida. Sem base, o indicador é ausente. |

Datas de marcos entre os anos 2000 e 2100 e intervalos até 3.650 dias seguem os limites de qualidade da Cronoanálise. Durações informadas sem datas participam da estatística de fase, mas não criam uma janela total para o checklist.

As comparações por área, contrato de gestão, modalidade e tipo mostram **conformes, NC e base avaliada**, além dos tempos. Não classificam automaticamente as melhores áreas. O painel também compara checklists avaliados com e sem NC, sem atribuir causalidade ao tempo. A tabela de categorias inclui participação e percentual acumulado para orientar a investigação.

## Três diagramas, uma página

| Visualização | Opções | Unidade |
| --- | --- | --- |
| Sankey — Fluxo das análises | De 2 a 6 níveis configuráveis; padrões de 5 ou 6 níveis com diretoria/entidade na origem e fase/categoria no destino. | Itens avaliados, NC, dias de fase ou checklists. |
| Cordas — Análise de conexões | Área/modalidade associadas a categorias NC, resultados das respostas ou fases. As dimensões são limitadas à medida. | Itens avaliados, NC, dias de fase ou checklists. |
| Funil — Cobertura da avaliação | Total → avaliados → concluídos avaliados → concluídos sem NC. Distribuições por incidência/situação são alternativas identificadas. | Na cobertura, subconjuntos reais com largura proporcional à quantidade. |

Nos modos de **dias**, a espessura representa a soma das durações das fases. Essa soma pode incluir fases sobrepostas e não equivale ao tempo decorrido do processo. Fases de zero dia permanecem nas tabelas, mas não geram faixas de largura zero nos diagramas.

As categorias de NC podem aparecer várias vezes num checklist; sua contribuição é a quantidade real de itens. A lista vinculada deduplica os IDs dos checklists. O Sankey conserva todas as colunas anteriores e o resultado conforme/NC ao selecionar uma faixa, inclusive quando caminhos compartilham nós intermediários.

### Configuração dos níveis do Sankey

“Quantidade de níveis” abre um seletor por coluna, de 2 a 6. As dimensões são diretoria/entidade, diretoria, entidade com vínculo explícito, modalidade, tipo de checklist, situação do checklist, resultado dos itens, ajustes do checklist, área, categoria da NC e fase. As opções variam com a medida. Ao escolher uma dimensão já usada em outro nível, as duas colunas trocam de posição. A preferência fica salva neste navegador. Configurações personalizadas anteriores são preservadas; as antigas leituras padrão recebem a nova hierarquia.

Leituras sugeridas:

- Conformes e NC: **diretoria/entidade → modalidade → resultado dos itens → ajustes do checklist → área → categoria da NC**.
- Somente NC: **diretoria/entidade → modalidade → situação do checklist → área → categoria da NC**.
- Tempo: **diretoria/entidade → modalidade → situação do checklist → área → fase**.
- Volume: **diretoria/entidade → modalidade → tipo de checklist → situação do checklist → área**.

No fluxo de qualidade, itens conformes terminam em “Conforme — sem categoria de NC”; apenas itens NC recebem categorias de erro. “Ajustes confirmados” se refere à confirmação registrada no checklist. Não comprova ajuste individual de cada item e não transforma sua resposta original em conforme. A divisão acompanha os itens NC, mantendo a base total em cada coluna.

Fase fica disponível na medida de dias; categoria, nas medidas de itens. O cadastro não liga cada item NC a uma fase, portanto não é criada uma associação artificial entre fase e categoria. Checklists não são multiplicados por suas várias categorias.

A relação entre área, diretoria e entidade vem de `OrganogramaEstruturaCatalog`, compartilhado com a própria página do Organograma. A busca sobe pelos pais da unidade cadastrada. Nos ramos regionais, a superintendência identifica AGEVAP, AGEDOCE, AGEGRANDE ou AGEGOIÁS. Para áreas centrais sem vínculo regional explícito, o nível combinado mostra somente a diretoria; a entidade separada permanece “Entidade não identificada”. Não se utiliza empresa do usuário ou contrato para preencher essa lacuna.

A DIPLAE é reconhecida como a própria Diretoria de Planejamento e Ações Estratégicas: seus registros não são distribuídos entre gerências planejadas. A mesma regra vale para as outras diretorias cadastradas diretamente como área. Comunicação preserva o vínculo direto com a Presidência. Áreas ausentes ou desconhecidas ficam sem diretoria identificada.

Com mais níveis, a largura do diagrama aumenta e o painel permite rolagem, arraste e zoom para manter os rótulos legíveis. O último seletor identifica o destino, que pode ser reorganizado pelo usuário.

### Filtros do Sankey

O painel retrátil **Filtros do Sankey** permite escolher um campo e marcar vários valores. A lista tem busca sem distinção de acentos, altura limitada e rolagem interna. Os valores ativos aparecem em etiquetas removíveis; também é possível limpar um campo ou todos os filtros desta medida.

Os campos disponíveis incluem as dimensões compatíveis com a medida, contrato de gestão, resultado do checklist e incidência de NC. Categoria aparece nas medidas de itens e fase na medida de dias. Um campo pode ser filtrado mesmo sem estar entre os níveis desenhados. Valores do mesmo campo são alternativas; campos diferentes são combinados. Por exemplo: categoria documental **e** uma diretoria, ou fase de abertura **e** duas modalidades.

O filtro de categoria conta apenas os itens correspondentes, e o de fase soma apenas os dias das fases escolhidas. Não se atribui a cada categoria a totalidade das NC de seu checklist. Marcar vários contratos atendidos pelo mesmo checklist não duplica o fluxo. As opções consideram os outros filtros ativos; seleções sem dados no recorte continuam visíveis para remoção.

Esses filtros refinam **somente o Sankey**. O painel informa a quantidade/unidade filtrada e os checklists distintos. Indicadores, tabelas e demais visualizações continuam no recorte principal. As escolhas são lembradas no navegador separadamente para cada medida, sem alterações no banco.

Área, modalidade, contrato de gestão, situação e período são filtros compartilhados no topo da página. O período considera a **criação do checklist**, com ambos os limites inclusivos. Sem período, registros sem data também entram e são sinalizados. Dados ausentes permanecem explícitos. Um checklist pode atender a vários contratos: as linhas por contrato não são aditivas, enquanto os totais gerais permanecem deduplicados.

Clicar em faixa, nó, conexão ou grupo das tabelas mostra os checklists vinculados (até 100 na listagem). Etiquetas com quantidade e unidade percorrem as ligações, acompanhadas de totais fixos, efeitos de foco/hover, dicas, zoom, arraste e pausa. A passagem não é um novo evento, e a velocidade não representa desempenho. A preferência de movimento reduzido é respeitada.

## Tema e listagens

O menu mantém logos, links e regras de acesso do Controle Interno. Os grupos Operação, Análise, Administração e Suporte são retráteis, abrem o grupo da página atual e funcionam também no menu compacto. Em telas menores, o menu abre como gaveta com fechamento por Escape, fundo sobreposto e foco contido.

As 16 paletas usam os tokens do PCA atualizado, com modo claro/escuro e preferências locais `ci-palette` / `ci-theme`. As tabelas de processos, checklists e usuários usam a estrutura do `sgq-tables.css`: Inter Tight no conteúdo, JetBrains Mono nos cabeçalhos/dados numéricos, cabeçalho neutro, bordas leves e escala comum. Títulos usam Bricolage Grotesque. As fontes possuem alternativas de sistema.

A base tipográfica é de 13 px e a escala desktop é de 90%, como no SGQ. O sidebar mede 236 px aberto e 72 px recolhido antes da escala. Em janelas de até 992 px e na impressão, a escala é normal. As logos transparentes em `static/brand/` recebem o filtro branco somente no sidebar; os relatórios mantêm seus próprios arquivos coloridos.

## Arquivos principais

- `ExecutivoService.cs`: consulta autenticada, normalização e recorte de checklists.
- `OrganogramaEstruturaCatalog.cs` / `OrganogramaVinculos.cs`: estrutura compartilhada e resolução de diretoria/entidade sem alterar registros do banco.
- `ExecutivoMetricas.cs`: qualidade, comparações, percentis e duração dos marcos.
- `ExecutivoController.cs`: página e API `/api/dashboard/executivo`, sem cache.
- `executivo_graphs.js`: agregação e geometria dos diagramas, testadas em Node.
- `script_executivo.js` / `style_executivo.css`: interação, animações e layout do painel.
- `theme_orcamentario.css`: tokens compartilhados com `APP-SGQ-NOVO/pca-module/src/styles.css`.
- `theme_workspace.css` / `workspace_shell.js`: aplicação do tema e navegação.
- `style_workspace_tables.css`: padrão das tabelas adaptado do SGQ atualizado.

D3 e suas licenças são servidos localmente em `wwwroot/lib/d3`; os gráficos não dependem de outro aplicativo em execução.

## Validação e atualização

```powershell
dotnet test 'APP-CI-ATUALIZADO versaoCsharp.sln' -c Release
node --test tests/executivo_graphs.test.cjs
node --test tests/workspace_geometry.test.cjs
```

Os comandos Docker são executados pelo usuário. Depois de revisar as alterações, ele pode atualizar sua instalação com:

```powershell
docker compose up -d --build web
```

Essa alteração não requer migração de banco. A validação local usa SQLite e dados fictícios isolados; a aplicação já em execução somente recebe os novos arquivos depois da reconstrução pelo usuário.
