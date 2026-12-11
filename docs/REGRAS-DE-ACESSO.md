# Navegação e regras de acesso

Conferência de 09/12/2026. O menu reflete as permissões das rotas; ocultar um link não substitui a autorização no servidor.

| Recurso | Administrador (`USER_ADM`) | Controle Interno (`USER_CI`) | Usuário padrão (`USER_PADRAO`) |
| --- | --- | --- | --- |
| Administração → Organograma | Consulta e manutenção | Bloqueado | Bloqueado |
| Administração → Usuários | Cadastro e gestão | Bloqueado | Bloqueado |
| Operação → Processos e Checklists | Permitido | Permitido | Bloqueado |
| Operação → Fluxo Árvore | Permitido | Permitido | Permitido |
| Análise → CI, Cronoanálise e Executivo | Permitido | Permitido | Permitido |
| Análise → Relatórios | Permitido | Permitido | Permitido |
| Suporte → Meu Perfil e Guia do Usuário | Permitido | Permitido | Permitido |

O Organograma exige administrador na página `/Organograma` e em todas as operações de `/api/organograma/funcionarios`: consultar, criar, editar e excluir. Os demais perfis recebem bloqueio mesmo informando o endereço diretamente. Alterações também exigem token antiforgery.

A API de usuários permite que um perfil não administrador consulte sua própria conta e altere a própria senha. Ela não permite consultar outras contas nem promover o próprio perfil: os campos administrativos enviados nessa atualização são descartados. A listagem completa, o cadastro e a exclusão são exclusivos do administrador.

Sem sessão, as telas protegidas encaminham ao login e as APIs retornam 401. Um perfil autenticado sem permissão recebe 403 nas APIs. O cookie é revalidado contra a conta atual: desativação, exclusão, troca de senha, empresa ou perfil invalidam a sessão anterior.

## Ajustes desta revisão

- Organograma movido de Operação para Administração, ao lado de Usuários, preservando a exclusividade do administrador.
- Guia do Usuário atualizado com a localização e a regra de acesso.
- A entrada `/` passou para o controlador de navegação. Antes ela herdava a restrição de operação e bloqueava o usuário padrão, que pode consultar dashboards. Agora encaminha usuários autenticados ao dashboard CI e visitantes ao login.
- Testes HTTP verificam o menu renderizado, acesso direto, leitura e escrita da API do Organograma, antiforgery, telas de operação, dashboards e entrada inicial para os três perfis e visitantes. O host de testes usa SQLite em memória e autenticação fictícia restrita ao projeto de testes; não acessa o banco em uso.

Não houve mudança de perfis de usuários nem execução de Docker. Para disponibilizar as alterações, o usuário precisa reconstruir o serviço web.
