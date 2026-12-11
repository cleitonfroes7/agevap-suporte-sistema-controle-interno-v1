# APP-CI-ATUALIZADO (versaoCsharp)

Aplicacao web para controle interno de processos e checklists, com dashboards e relatorios.

## Stack

- .NET 8 (ASP.NET Core MVC)
- Entity Framework Core + Pomelo (MySQL)
- Autenticacao por cookie
- Antiforgery (CSRF)
- Logger em arquivo (Logs/)

## Funcionalidades

- Login e cadastro inicial de usuario
- Cadastro e listagem de processos
- Criacao e edicao de checklists
- Cronoanalise por fase
- Dashboards de conformidade e estatisticas
- Dashboard Executivo com Sankey, cordas e funil na mesma pagina ([documentacao](docs/DASHBOARD-EXECUTIVO.md))
- Impressao de relatorios

## Requisitos

- .NET SDK 8
- MySQL

## Configuracao

1) Para ambiente local, ajuste a connection string em `appsettings.Development.json` ou use variaveis de ambiente. O ambiente Python `.venv` nao e necessario para executar a aplicacao C#.
2) Para producao com Docker/Dockploy, use variaveis de ambiente e siga `DEPLOY.md`.
3) Garanta que o schema do banco exista e esteja alinhado com os modelos (tabelas usuario, processo, checklist, elemento, item, crono_analise).

## Executar

No diretorio do projeto:

```bash
dotnet restore
dotnet run
```

O console informara a URL. Por padrao (launchSettings), usa:
- http://localhost:5014
- https://localhost:7281

## Docker / Dockploy

- O arquivo `docker-compose.yml` esta preparado para receber segredos por variaveis de ambiente.
- O compose exige credenciais no `.env` e cria um usuario dedicado no MySQL em volumes novos. Para volumes existentes, siga `DEPLOY.md`.
- Antes de publicar no Dockploy, defina as variaveis obrigatorias descritas em `DEPLOY.md`.
- Use `.env.example` apenas como referencia; nao versione `.env` real com credenciais.
- O bootstrap de administrador agora pode ser controlado por configuracao, mantendo compatibilidade com o modo legado atual.

## Fluxo inicial

1) Em uma base existente, entre com uma conta administradora para cadastrar usuarios em `/novo-usuario`. Essa rota exige o perfil `USER_ADM`; nao existe cadastro publico do primeiro usuario.
2) Faça login em `/login`.
3) Navegue nas telas:
   - `/TELA-LISTA-PROCESSO`
   - `/TELA-LISTA-CHECKLIST`
   - `/DASHBOARD-CONF`
   - `/DASHBOARD-CRONO`
   - `/DASHBOARD-EXECUTIVO`

## Estrutura de pastas

- `Controllers/` rotas MVC e APIs
- `Services/` regras de negocio
- `Data/` DbContext
- `Models/` entidades
- `Views/` telas
- `wwwroot/` assets estaticos
- `Logging/` logger de arquivo

## Logs

Os logs em arquivo ficam em `Logs/` (configuracao em `appsettings*.json`).


## Validacao

```bash
dotnet test "APP-CI-ATUALIZADO versaoCsharp.sln" -c Release
```

Os testes usam SQLite em memoria, sem acessar a base real. Cobrem gravacao com NoTracking, edicao JSON de checklists, revogacao de sessoes e calculos dos relatorios.

Os relatorios em `/TELA-RELATORIO` oferecem sintese executiva, nao conformidades e cronoanalise, com filtro por periodo, modalidade e area. A previa usa `/api/relatorios/documento` e o PDF paginado usa `/api/relatorios/pdf`; `/api/relatorios` preserva o retorno JSON. Os calculos compartilham as regras do dashboard executivo. O periodo filtra a criacao dos checklists; "Todo o historico" inclui registros sem data. As logos sao locais e o PDF tem texto selecionavel, sem captura de tela ou dependencia de CDN. Consulte [Relatorios de acompanhamento](docs/RELATORIOS.md).
