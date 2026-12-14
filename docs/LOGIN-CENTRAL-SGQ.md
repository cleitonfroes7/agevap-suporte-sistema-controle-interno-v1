# Login central do Controle Interno pelo SGQ

Implementação preparada localmente em 14/12/2026. Não foi ativada em produção.

## Funcionamento

O usuário escolhe Entrar com SGQ. O navegador segue para o SGQ, que executa
seu login normal, incluindo bloqueios e autenticação em duas etapas quando
configurada. O Controle Interno não recebe a senha. O retorno utiliza código
descartável, PKCE S256 e correlação protegida por Data Protection.

O código vale dois minutos e é consumido uma única vez. O retorno do navegador
deve coincidir exatamente com o endereço cadastrado. O cookie de correlação é
HttpOnly, SameSite=Lax, Secure em produção e vale três minutos. A sessão local
é criptografada, não tem renovação deslizante e dura no máximo oito horas,
respeitando o limite concedido pelo SGQ. Edições do próprio acesso preservam
o vencimento original.

A cada requisição autenticada, o CI confere seu usuário local e revalida ID e
SecurityStamp no SGQ. Desativação, bloqueio ou troca do stamp no SGQ revogam o
acesso. Uma indisponibilidade resulta em erro 503, sem fallback para senha
local; o cookie válido não é apagado apenas por uma falha temporária.
Sair do Controle Interno encerra sua sessão local. A sessão do SGQ e as dos
outros aplicativos não são encerradas por essa ação.

## Identidade e autorização

- O identificador estável é `usuario.sgq_user_id`, único e opcional.
- Os IDs locais e seus vínculos históricos são preservados.
- Um novo usuário autenticado recebe `USER_PADRAO`, nunca o papel Admin do SGQ.
- `USER_CI`, `USER_ADM`, entidade da conta e bloqueio local são geridos no CI.
- O login nunca reativa automaticamente um acesso local desativado.
- Para um cadastro existente sem vínculo, a associação automática por e-mail
  exige e-mail verificado no SGQ. Caso contrário, um administrador deve
  confirmar o vínculo explicitamente na gestão de acessos.
- Quando o e-mail mudou, o administrador seleciona o cadastro local anterior
  e a identidade SGQ correspondente. O ID local, sua senha antiga e histórico
  são mantidos. O nome/e-mail passam a acompanhar a identidade escolhida.
- Senhas antigas permanecem apenas para compatibilidade do modo local. No
  modo SGQ o backend recusa autenticação e alteração de senha local. Novos
  registros locais recebem um marcador aleatório, sem cópia de senha ou hash
  do SGQ. Nome, e-mail e senha são geridos no SGQ.

No modo central a lista de gestores consulta os usuários ativos do diretório
SGQ; não depende de todos terem entrado antes no Controle Interno e não
importa centenas de contas para preencher o seletor. Sem o modo central,
a lista continua consultando os usuários ativos da tabela `usuario` do CI.

## Publicação coordenada, sem modificar a referência visual

O projeto de referência `APP-SGQ-NOVO` não foi alterado. O arquivo
`integrations/sgq/ControleInternoAuthController.cs` é um adaptador pronto para
ser revisado e incluído em `GestaoDeQualidade/Controllers` pelo responsável
pelo SGQ. Ele não é compilado nem hospedado dentro do Controle Interno.
Nos testes, esse mesmo arquivo é compilado contra o contrato Identity e
participa do fluxo HTTP completo, com bancos SQLite isolados.

O adaptador expõe somente autorização/resgate SSO, validação de sessão e
diretório ativo. Não oferece alteração de senha, criação ou exclusão de contas.
Usa uma chave exclusiva deste consumidor. Não reutilizar a chave do PCA.

### 1. Publicar o adaptador no SGQ

Incluir o controller no projeto SGQ e acrescentar ao environment do serviço
SGQ, em seu Compose, as seguintes entradas:

```yaml
ControleInterno__SharedSecret: ${CI_SGQ_SHARED_SECRET:?Defina a chave exclusiva do CI}
ControleInterno__PublicUrl: ${CI_PUBLIC_URL:-https://ci.agevap.org.br}
```

Definir essas variáveis no Dokploy do SGQ e publicar o SGQ primeiro. O endereço
de retorno esperado é `https://ci.agevap.org.br/auth/sgq/retorno`.
O SGQ já fornece UserManager, Identity cookie e IMemoryCache utilizados pelo
adaptador. O cache descartável de códigos requer a mesma instância no pedido
de autorização e no resgate; antes de escalar o SGQ para várias réplicas,
substituir esse armazenamento por um cache distribuído com consumo atômico.

Uma chave pode ser gerada pelo responsável em PowerShell:

```powershell
$ciSsoBytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($ciSsoBytes)
[Convert]::ToBase64String($ciSsoBytes)
```

Guardar a chave somente nos segredos/variáveis dos dois serviços. Ela nunca
vai para o Git ou para o navegador.

### 2. Publicar o CI ainda com login local

Configurar no CI:

```env
SGQ_AUTH_ENABLED=false
SGQ_AUTH_BASE_URL=https://sgq.agevap.org.br
CI_PUBLIC_URL=https://ci.agevap.org.br
CI_SGQ_SHARED_SECRET=<a mesma chave exclusiva configurada no adaptador>
```

Os dois Compose deste repositório já encaminham essas variáveis para o CI.
O código vem desativado por padrão, portanto publicar os arquivos sem a
configuração completa não troca o login atual.

Nesta atualização, a compatibilidade de esquema acrescenta apenas a coluna
opcional `usuario.sgq_user_id`, seu índice único e amplia `usuario.email`
de 100 para 254 caracteres. Não importa contas, não reatribui IDs e não
apaga registros. Manter ApplyMigrations=false no Dokploy e a compatibilidade
habilitada, devido ao histórico EF antigo já identificado. A migration nova
atende ambientes com histórico alinhado e bloqueia reversão destrutiva.

### 3. Vincular antes os administradores e conferir divergências

Entrar com o administrador local e abrir Administração / Usuários. Quando
as URLs e a chave estão configuradas, essa página mostra o diretório SGQ e
os vínculos locais. Selecionar a pessoa e o cadastro local a preservar,
conferir a entidade da conta e salvar o perfil local correto. Vincular todos
os administradores necessários antes da troca do login.

Na leitura de produção desta análise, 12 dos 14 usuários do CI tinham
correspondência exata por e-mail no SGQ. As duas divergências precisam ser
conferidas; não presumir identidade apenas pelo nome. Se a mesma pessoa usa
outro e-mail no SGQ, fazer o vínculo explícito ao cadastro local anterior.
Se faltar conta no SGQ, providenciar seu cadastro central por seu responsável.

### 4. Ativar e conferir

Depois de validar o diretório e os vínculos, definir `SGQ_AUTH_ENABLED=true`
no CI e atualizar apenas o serviço web. Entrar novamente pelo botão SGQ.
Conferir administrador, usuário CI, usuário padrão e o seletor de gestores.
O usuário executa os comandos Docker e as publicações nos dois projetos.

Não apontar a conexão principal do CI para o banco SGQ. Não copiar
AspNetUsers sobre usuario e não importar o banco local em produção.

## Testes

Os testes locais cobrem o fluxo HTTP completo dos dois lados, consumo único
do código, PKCE, state, retorno local, diretório protegido, preservação do
ID/perfil/senha locais, vínculo manual com e-mail diferente, papel mínimo,
controle de acesso, antiforgery, vencimento da sessão, bloqueio/desativação,
troca de stamp e indisponibilidade sem fallback. As contas são sintéticas.

Nenhum teste usa credenciais de usuários reais ou faz login em produção.

Validação final: 155 testes .NET e 65 testes Node aprovados. Também foram
executados dois testes de atualização em esquemas MySQL temporários: um pela
compatibilidade real da aplicação, repetida para conferir idempotência, e outro
pela migration nova. Ambos preservaram IDs, senhas, perfis e referência
histórica; validaram o vínculo explícito com e-mail alterado, novo acesso
padrão e rejeição de identidade SGQ duplicada. Os esquemas sintéticos foram
removidos ao final; o banco em uso não foi alterado.
