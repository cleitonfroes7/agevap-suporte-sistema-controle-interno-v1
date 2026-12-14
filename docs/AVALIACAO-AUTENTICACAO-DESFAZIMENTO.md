# Avaliação da integração de identidade do Desfazimento

Leitura realizada em 14/12/2026, sem alterações de contas, permissões ou dados.

## Evidências confirmadas

O SGQ e a conexão de identidade configurada no projeto Desfazimento apontam
para a mesma base `sgq` e utilizam a mesma conta SQL, `sgquser`.
Essa conta não é root e não possui privilégios globais de superusuário.
Porém, possui permissões amplas sobre toda a base `sgq`, incluindo SELECT,
INSERT, UPDATE, DELETE, CREATE, DROP, ALTER, INDEX e outras operações de DDL.
O banco de negócio do SGQ e sua identidade estão na mesma base.

O banco de negócio consultado no contêiner MariaDB do Desfazimento contém
uma tabela Usuarios com `SgqUserId`, além de perfil e estado locais. Foram
encontrados 353 cadastros locais, dos quais 329 tinham vínculo SGQ preenchido.
Essas contagens não comprovam como o login valida cada conta em tempo de execução.

## Avaliação

Compartilhar uma fonte de identidade pode ser uma decisão válida. O ponto
concreto a corrigir é o uso de uma credencial com escopo muito superior ao
necessário para autenticar. Se essa credencial for utilizada pelo app e o
Desfazimento sofrer uma falha ou executar uma rotina indevida, suas permissões
possibilitam modificar ou apagar contas, tabelas e documentos do SGQ.

Isso contraria a recomendação de privilégio mínimo para contas de aplicação
da [OWASP Database Security Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Database_Security_Cheat_Sheet.html).
A observação representa exposição de impacto; não é evidência de invasão ou
de que alguém tenha utilizado essas permissões indevidamente.

## Orientação ao responsável

Priorizar autenticação por API/SSO, com uma credencial exclusiva e escopo
restrito por aplicativo. Se o acesso SQL direto for mantido temporariamente,
criar uma conta separada para o Desfazimento e conceder somente os objetos e
operações comprovadamente necessários. Testar o login e os bloqueios antes
de substituir a conexão.

Não reduzir ou revogar as permissões de `sgquser` de forma isolada: a mesma
conta é utilizada pelo próprio SGQ, e essa ação pode interrompê-lo. A troca
deve ser coordenada entre os responsáveis, preservando a conexão do SGQ.

Também conferir no código do Desfazimento: validação de Ativado e Lockout,
respeito à autenticação em duas etapas, revogação por SecurityStamp e eventual
fallback para senhas locais. Essas verificações de código não foram concluídas
nesta leitura; não há base para declarar esses mecanismos corretos ou falhos.
Sobre revogação e proteção de sessões, consultar a
[OWASP Session Management Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html).

## Limite da avaliação

Foram conferidos os metadados/configuração do Dokploy, os privilégios efetivos
da conta na base SGQ e a estrutura/vínculos do banco do Desfazimento. Esta
avaliação não substitui auditoria integral do código, nem teste de invasão.
Não foram executados logins de usuários reais, alterações de grants,
reinicializações ou implantações.
