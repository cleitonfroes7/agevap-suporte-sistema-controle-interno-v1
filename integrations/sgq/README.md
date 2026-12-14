# Adaptador SGQ para o Controle Interno

`ControleInternoAuthController.cs` deve ser incluído no projeto SGQ pelo seu
responsável. A cópia de referência `APP-SGQ-NOVO` permanece sem alterações.
Este arquivo é excluído da compilação do Controle Interno e compilado nos
testes para verificar o contrato e o fluxo de autenticação.

O guia de publicação, configurações e vínculo dos administradores está em
[Login central SGQ](../../docs/LOGIN-CENTRAL-SGQ.md).

Não basta publicar o Controle Interno e ativar uma variável: o adaptador e
a chave exclusiva precisam estar disponíveis no SGQ primeiro. O login
central permanece desativado por padrão até a ativação coordenada.

No CI, ativar o SSO acrescenta uma opção ao formulário local. Toda entrada
SGQ recebe apenas perfil comum; perfis administrativos existentes continuam
disponíveis somente pela entrada com senha local do Controle Interno.
