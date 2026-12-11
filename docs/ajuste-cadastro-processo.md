# Cadastro de processos: SIGAD, SIGA e gestores

Alterações preparadas somente no Controle Interno. O APP-SGQ-NOVO foi consultado como referência, sem alterações. Nenhum banco em execução foi modificado durante o desenvolvimento.

- O campo atual `processo.numero` passa a ser identificado como SIGAD. Novos números ou alterações devem seguir `12345.123456/2026` (5 dígitos, ponto, 6 dígitos, barra, 4 dígitos). Todos os dígitos variam. Números antigos permanecem aceitos quando não são alterados.
- SIGA é opcional, aceita texto livre de até 200 caracteres e pode ser removido na edição. Aparece na listagem e nos detalhes e participa da pesquisa. Não tem restrição de unicidade.
- A única coluna adicional é `processo.numero_siga`, anulável. IDs e vínculos de processos/checklists são mantidos. A migração EF e a rotina de compatibilidade contemplam a coluna.
- Gestor oferece sugestões da tabela já existente `organograma_funcionario`, com nome, área e e-mail. Continua armazenando o nome e permite digitação, preservando registros antigos. Não depende do SGQ estar disponível e não importa contas ou senhas do SGQ.
- As três gerências AGEDOCE e respectivas coordenações foram acrescentadas ao catálogo de áreas e à hierarquia regional. Adriano, Juliana e Miquéias são incluídos na tabela de funcionários somente se ainda não existirem por nome ou e-mail; registros existentes não são sobrescritos. Não são criadas contas de acesso.
- No Ato Convocatório P1, o item 3.1 passa a mencionar “o gestor do processo e o gestor substituto”. A rotina corrige também a redação antiga exata dos itens já salvos desse tipo, preservando análises, justificativas e perguntas personalizadas.

As inclusões de funcionários e a correção dos itens existentes são aplicadas na inicialização com `DatabaseInitialization:RunCompatibilityPatches=true` (configuração atual). A migração é aplicada com `ApplyMigrations=true`.

## Atualização pelo responsável

No diretório do Controle Interno, para o ambiente que usa `docker-compose.yml`:

```powershell
docker compose up -d --build web
```

O comando deve ser executado pelo usuário. Não é necessário recriar o banco ou remover volumes. Se utilizar outro arquivo Compose, informe-o com `-f`.

## Validação local isolada

```powershell
dotnet test tests/ControleInterno.Tests/ControleInterno.Tests.csproj --configuration Release --no-restore
node --test tests/*.test.cjs
```

Os testes .NET usam SQLite em memória. Os testes Node verificam também a máscara SIGAD. A atualização não foi executada nos contêineres.
