# Operacao com Docker e Dockploy

## Docker local com banco existente

O compose exige MYSQL_ROOT_PASSWORD, DB_USER e DB_PASSWORD no arquivo .env. Nao existem mais senhas padrao no compose. O MySQL usa o mesmo volume mysql_app_ci_data e publica a porta 3308 somente em 127.0.0.1. A aplicacao usa um usuario dedicado.

Para preparar uma instalacao local antiga cujo container se chama app_ci_v3_db:

```powershell
python scripts/secure_local_docker.py
docker compose up -d --build
```

O script verifica que o container pertence a esta pasta, faz backup em Documents/Backups/app-controle-interno, cria o usuario app_ci_user e grava as credenciais no .env ignorado pelo Git. Se a senha root ainda for a antiga senha padrao, ela e substituida. Depois do script, recrie os containers para que usem as novas credenciais. O volume nao e apagado nem reinicializado.

NUNCA execute `docker compose down -v` para atualizar esta instalacao: isso removeria o volume do banco.

O .env guarda credenciais locais. Nao o publique nem compartilhe. Os dumps locais continuam no disco, mas estao ignorados pelo Git e excluidos do contexto de build. Dumps ja presentes em commits antigos continuam no historico; esta alteracao nao reescreve o historico.

## Instalacao nova

Copie .env.example para .env e substitua todos os valores CHANGE_ME por senhas fortes e distintas antes de subir os servicos. DB_USER deve ser um usuario proprio da aplicacao, nunca root. DB_NAME e MYSQL_DATABASE devem apontar para a mesma base.

O script db/003_create_app_user.sh recebe DB_USER e DB_PASSWORD pelas variaveis MYSQL_APP_USER/MYSQL_APP_PASSWORD do servico db. Ele so roda na inicializacao de um volume novo. Um volume ja existente exige a preparacao descrita acima ou provisionamento administrativo equivalente.

O cadastro de usuarios pela interface exige um administrador existente. O bootstrap publico de administrador permanece desativado. Provisionar o primeiro administrador e uma etapa separada e controlada; nao habilite cadastro anonimo para resolver isso.

## Dockploy com banco externo

Use docker-compose-dockploy.yml e configure no Dockploy:

```env
DB_HOST=seu-host-mysql
DB_PORT=3306
DB_NAME=app5p
DB_USER=app_ci_user
DB_PASSWORD=senha-forte-do-usuario-dedicado
APP_HTTP_PORT=5016
DATA_PROTECTION_KEYS_PATH=/root/.aspnet/DataProtection-Keys
```

Crie o usuario dedicado e conceda SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX e REFERENCES somente na base da aplicacao. Nao reutilize as credenciais locais. Para bases externas existentes, confirme o baseline das migrations antes de ativar ApplyMigrations.

O compose do Dockploy preserva ApplyMigrations=false, EnsureCreatedIfNoTables=false e RunCompatibilityPatches=true. O compose local usa a configuracao de appsettings.json; a base existente precisa estar alinhada ao historico do EF.

Configure HTTPS no proxy do ambiente publicado. Preserve os volumes das chaves de autenticacao e dos logs.

## Verificacao e atualizacao

```powershell
dotnet test "APP-CI-ATUALIZADO versaoCsharp.sln" -c Release
docker compose up -d --build
docker compose ps
curl.exe http://localhost:5016/health
```

O healthcheck web verifica o acesso ao MySQL. Ambos os servicos devem ficar healthy. O fuso da aplicacao e America/Sao_Paulo.

As sessoes sao revalidadas a cada requisicao. Desativacao ou exclusao da conta, troca de senha, perfil ou empresa invalida o cookie anterior. A primeira atualizacao para essa versao exige que os usuarios entrem novamente.

Os testes usam uma base SQLite em memoria. A validacao de integracao deve usar uma base separada antes de aplicar mudancas de esquema em dados reais.
