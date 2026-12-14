# Relatórios de acompanhamento

Acesso exclusivo ao perfil `USER_ADM`, no grupo **Administração** do menu. A restrição também se aplica à página por endereço direto e às APIs JSON, de prévia e de PDF.

`/TELA-RELATORIO` gera uma síntese de não conformidades e cronoanálise. O tipo selecionado oferece a síntese completa ou o foco em NC/tempos. O padrão é todo o histórico; os períodos de 7, 30, 90 e 365 dias usam a criação do checklist, com corte no horário de Brasília. Há filtros por modalidade e área.

## Conteúdo e regras

- O resumo mostra contratações distintas, checklists, itens NC, contratações com NC sem confirmação de ajustes, conformidade, mediana e P90 das janelas dos checklists.
- A análise de NC apresenta as seis categorias e seis áreas com maior quantidade de apontamentos e os cinco contratos de gestão com mais NC. Bases, taxas e limites da seleção estão indicados. Linhas por contrato não são aditivas quando o checklist atende a vários contratos.
- A cronoanálise mostra as seis fases com maior P90 e oito contratações para acompanhamento. A ordem considera NC sem confirmação, quantidade de NC e janela registrada; não é uma classificação de atraso.
- A janela por processo reúne os marcos válidos dos checklists selecionados. Ela não soma fases sobrepostas e não mede o tempo de uma fase ainda aberta ou a execução completa do contrato.
- Conclusão refere-se ao checklist. A confirmação de ajustes não reclassifica NC originais como conformes nem comprova correção individual de cada item.
- Dados ausentes permanecem explícitos. A duração usa as mesmas regras de `ExecutivoMetricas`: datas válidas, limite de 3.650 dias e zero válido. Intervalos invertidos/anos inválidos não reaproveitam duração antiga.

O relatório reutiliza `ExecutivoService` e `ExecutivoMetricas`, evitando divergências em categorias, contratos, filtros e durações. A API JSON anterior permanece em `/api/relatorios`, com os campos anteriores e informações complementares. `todoPeriodo=true`, `area` e `contrato` são parâmetros adicionais; `dias` continua entre 1 e 3.650.

## Documento e PDF

`/api/relatorios/documento` renderiza `_RelatorioDocumento.cshtml`. `/api/relatorios/pdf` usa o mesmo modelo Razor e a mesma folha `style_relatorio_documento.css`, com paginação A4, cabeçalhos de tabelas, rodapés e numeração. Há texto selecionável e logos AGEVAP, AGEDOCE, AGEGRANDE e AGEGOIÁS incorporadas no documento. A identificação do emitente usa a empresa da conta e não restringe nem atribui entidade aos processos.

O PDF usa o Playwright já adotado pelo projeto e presente na imagem Docker existente. Não usa html2canvas, jsPDF ou Chart.js. O renderizador bloqueia requisições externas; imagens e CSS são locais/incorporados. Há limite de uma geração de PDF por vez por instância. A prévia continua disponível para imprimir se houver falha no renderizador.

Em desenvolvimento fora do Docker, `RelatorioPdf:ExecutablePath` permite indicar um Chromium local compatível. Na imagem Docker não é necessário configurar esse caminho. Os comandos Docker são executados pelo usuário.

## Validação e limites

Não há mudança de esquema, migração ou gravação de dados para essa funcionalidade. Os testes usam SQLite isolado e cobrem conciliação com o executivo, processos com múltiplos checklists, contratos exatos, histórico sem data, zero dia, intervalos inválidos, confirmações, horário de Brasília, permissões e escape HTML.

Na cópia de validação, relatório e executivo conferiram em 145 processos, 232 checklists, 351 itens NC e mediana de 53,5 dias. O PDF da síntese foi gerado e revisado visualmente em três páginas, com quatro logos por página e sem texto fora dos limites. Quantidades diferentes podem ampliar a paginação; as tabelas permitem continuação e repetem seus cabeçalhos.

A conferência de API/PDF e testes não substitui a verificação do container após a atualização pelo usuário. A base e os containers em uso não são alterados pela prévia.
