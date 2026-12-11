# Atualização consolidada — 11/12/2026

Este documento separa os ajustes confirmados nesta conversa das alterações locais anteriores encontradas na revisão para publicação. O histórico completo das conversas anteriores não está disponível; as mudanças anteriores foram conferidas no código, no diff e na documentação existente, sem atribuir todas à data de hoje.

## Ajustes confirmados nesta conversa

### Cadastro de processos

- Identificação do número existente como SIGAD, mantendo IDs, unicidade e vínculos dos processos/checklists.
- Máscara de cinco dígitos, ponto, seis dígitos, barra e quatro dígitos: `12345.123456/2026`. Todos os dígitos variam. Validação no formulário e no serviço.
- Preservação de números antigos fora da máscara ao editar outros campos. Alterar o próprio número exige o formato novo.
- Campo SIGA opcional, livre até 200 caracteres, com persistência, edição, remoção, exibição na listagem/detalhes e pesquisa.
- Campo Gestor com sugestões de nome, área e e-mail da tabela `organograma_funcionario` já existente no Controle Interno. Digitação e nomes antigos continuam aceitos; não houve importação da base SGQ.
- Catálogo de áreas e hierarquia com AGEDOCE — Gerência Técnica, de Apoio aos CBHs e Administrativa, mais as três coordenações equivalentes.
- Inclusão dos três funcionários informados (Adriano Ferreira Batista, Juliana Vilela Pinto e Miquéias Calebe Donde), somente se ainda não existirem por nome ou e-mail. Nenhuma conta de acesso é criada e registros existentes não são sobrescritos.

### Checklists

- Item 3.1 do Ato Convocatório P1: “gestor do processo e gestor substituto”, substituindo a referência ao agente responsável pela contratação. A redação antiga exata também é corrigida nos registros desse tipo, preservando respostas e justificativas.
- “Outros apontamentos” com blocos independentes de descrição e categoria, em criação e edição, para todos os modelos que utilizam esse campo.
- Adição e remoção de apontamentos; edição preservando IDs, sem duplicar registros ao salvar novamente.
- Cada apontamento é um registro NC independente na categoria correspondente. Continua pertencendo ao mesmo checklist; também integra a base de registros avaliados das taxas.
- Exigência de descrição/categoria de cada apontamento para concluir; rascunhos podem guardar pendências. Categorias exibidas nos detalhes e no registro NC do PDF.
- Textos antigos com várias observações permanecem em um bloco com a categoria original, sem classificação automática dos trechos.
- Substituição de “O código do item está correto?” por “A revisão do documento utilizado corresponde à vigente no SGQ?”, nos modelos equivalentes.
- Pergunta sobre anexação do relatório CATMAS no ETP F-0262.
- Pergunta sobre alinhamento ao Plano de Contratações Anual transferida do Termo de Referência para o DFD.
- Nove perguntas no final do Termo de Referência, antes de Outros apontamentos: especificação de produtos/serviços, obrigações da contratada, obrigações da contratante, código CATMAS, fonte dos recursos, garantias da proposta/comercial, apêndices, legislação aplicável e quantitativo coerente com o ETP.
- Pesquisa de preços: assinatura incluída nas informações do fornecedor; comparação de itens/quantidades com o TdR; referência de preços com prazo máximo de um ano.
- Conferência de equivalentes por conteúdo e seção, independentemente da numeração. Alterações nos modelos Ato Convocatório P1, Pedido de Cotação/Dispensa P1 e nos Termos de Referência de Consulta/Seleção AGEGOIÁS P1, conforme aplicável.
- Perguntas das seções alteradas renumeradas e inclusões posicionadas antes de Outros apontamentos. Essas alterações de conteúdo valem para novos checklists, preservando as perguntas/respostas dos existentes, além da correção específica do gestor já mencionada.

### Estrutura e validação

- Migrações e compatibilidade para `processo.numero_siga` e `item.apontamento_origem_id`, esta última com índice e vínculo de origem dos apontamentos adicionais.
- Testes para SIGAD/SIGA, preservação de legado, áreas/funcionários, apontamentos, categorias, edição, exclusão, vínculos e modelos JSON.
- Documentação dos impactos e dos comandos de atualização pelo usuário.

## Alterações anteriores incluídas na consolidação

### Interface e navegação

- Uniformização visual com a referência SGQ/PCA: temas claro/escuro, paletas, tipografia, cores, espaçamentos, tabelas, formulários, cabeçalhos e quatro logos institucionais.
- Escala desktop de 0,9, sidebar expandido/recolhido e grupos retráteis, com adaptação para telas menores e impressão.
- Correção de coordenadas de menus, arraste, dicas e conexões dos diagramas com escala da página.
- Remoção de cabeçalhos/rodapés redundantes, indicadores decorativos e textos inconsistentes; atualização do Guia e da página de erro.
- Organograma em Administração, ao lado de Usuários, com manutenção exclusiva do administrador.
- Ajuste da entrada `/` para encaminhar visitantes ao login e usuários autenticados ao dashboard sem bloquear o perfil de consulta.
- Rótulos “Contratos de gestão / fontes” em lugar de “Competências”, preservando os dados armazenados.

### Dashboards e análise executiva

- Novo Dashboard Executivo com Sankey, cordas e funil; indicadores, tabelas de categorias, áreas, contratos e tempos.
- Sankey com dois a seis níveis configuráveis, diretoria/entidade por hierarquia, filtros por listas com múltiplos valores, busca e persistência das escolhas.
- Etiquetas numéricas e unidades nas animações, conservação de quantidades e separação entre itens, checklists e dias.
- Relação entre áreas, diretorias e entidades centralizada no catálogo do organograma. Áreas sem vínculo regional explícito continuam sem entidade identificada.
- Confirmação de ajustes separada da resposta original: NC permanece NC no histórico.
- Recomposição dos 11 gráficos do dashboard CI, incluindo quatro gráficos pequenos, teia, categorias completas, incidência de NC e situação dos ajustes.
- Correção de séries fixas, escala da conformidade, médias não ponderadas, filtros exatos de contratos, categorias com acentos, gráficos em abas ocultas/recortes vazios e respostas antigas sobrescrevendo filtros recentes.
- Teia com cinco eixos fixos e referência visual identificada; distribuição com todas as categorias e lista legível, sem agrupamento anônimo.
- Cronoanálise com zero dia válido, média/mediana/P90 e distinção entre janela registrada e tempo de fase. Datas invertidas/inválidas não reaproveitam duração antiga e bloqueiam conclusão indevida.

### Relatórios

- Síntese executiva, não conformidades e cronoanálise na mesma área, com filtros por período, modalidade, área e contrato.
- Métricas compartilhadas com o executivo; distinção entre processos e checklists, bases das taxas, contratos múltiplos e dados ausentes.
- Acompanhamento por processo sem somar períodos de fase sobrepostos.
- Prévia em documento Razor e PDF A4 com texto selecionável, tabelas paginadas, cabeçalhos/rodapés e logos locais; documento sem dependência de CDN.
- Bloqueio de requisições externas pelo renderizador, limite de concorrência do PDF e alternativa de impressão pela prévia.

### Persistência, autenticação e operação

- Correções de gravação com rastreamento explícito em consultas, incluindo usuários, migração de hash legado, funcionários e normalização de categorias.
- Leitura correta de status/competência no JSON de edição; validação dos estados permitidos.
- Modelo Gestor pode concluir sem exigir marcos inexistentes em seu formulário.
- Revalidação de sessões a cada requisição; desativação/exclusão ou alteração de credenciais/perfil/empresa invalida cookies anteriores. Após a atualização, sessões antigas exigem novo login.
- Testes HTTP dos três perfis, navegação, operações, Organograma, antiforgery e relatórios.
- Endpoint de saúde verifica conexão com o banco; Compose com healthchecks, credenciais por variáveis, usuário dedicado e porta local do MySQL em loopback.
- Scripts de preparação/verificação local e documentação Docker/Dockploy. Os scripts que utilizam Docker foram apenas revisados, não executados nesta conversa.
- Dumps de dados reais retirados do versionamento, mantidos no disco e ignorados. Na preparação deste commit, arquivos locais de rollback e capturas temporárias também foram retirados do versionamento, sem excluí-los do disco. O histórico anterior não foi reescrito.

## Decisão discutida, ainda não implementada

Foi recomendada a inclusão de entidade obrigatória no processo, herdada pelos checklists, com classificação dos registros antigos e filtros globais. Esse novo campo não foi implementado nesta atualização. A identificação atual do executivo continua baseada no vínculo da área no organograma.

## Publicação e validação

O usuário autorizou publicar o mesmo commit em `main` nos dois remotos: `origin` (cleitonfroes7) e `agevap` (agevap-suporte). Nenhum comando Docker será executado por este agente. As mudanças de banco e de aplicação só entram em operação quando a versão publicada for implantada pelo ambiente correspondente.

Validação antes da publicação: testes .NET/Node, compilação e checagens de arquivos candidatos ao commit. A validação funcional anterior desta conversa aprovou 117 testes .NET, 53 testes Node e a checagem do formulário em Chromium isolado com APIs simuladas.
