(function () {
    const status = document.getElementById('statusAcessoSgq');
    const pessoas = document.getElementById('pessoaSgq');
    const locais = document.getElementById('acessosLocais');
    const cadastro = document.getElementById('cadastroLocalSgq');
    let usuarios = [];
    let diretorio = [];
    async function json(url, options) {
        const response = await fetch(url, { cache: 'no-store', ...options });
        const body = await response.json();
        if (!response.ok || body.success === false) throw new Error(body.message || 'Não foi possível concluir a operação.');
        return body;
    }
    function selecionar() {
        const pessoa = diretorio.find(p => p.id === pessoas.value);
        const local = usuarios.find(u => u.sgq_user_id === pessoa?.id || u.email?.toLowerCase() === pessoa?.email?.toLowerCase());
        cadastro.value = local?.id ? String(local.id) : '';
        document.getElementById('perfilSgq').value = local?.possui_senha_local ? local.perfil : 'USER_PADRAO';
        document.getElementById('perfilSgq').disabled = !local?.possui_senha_local;
        document.getElementById('empresaSgq').value = local?.empresa || (/@agedoce/i.test(pessoa?.email || '') ? 'AGEDOCE' : /@agegrande/i.test(pessoa?.email || '') ? 'AGEGRANDE' : /@(?:agegoias|goias\.gov)/i.test(pessoa?.email || '') ? 'AGEGOIAS' : 'AGEVAP');
    }
    async function carregar() {
        const resultado = await Promise.all([json('/api/usuarios/diretorio-sgq'), json('/api/usuarios')]);
        diretorio = resultado[0].pessoas; usuarios = resultado[1].usuarios;
        const cadastroAnterior = cadastro.value;
        cadastro.replaceChildren(new Option('Novo acesso ou correspondência por e-mail', ''));
        usuarios.forEach(u => cadastro.add(new Option(`${u.name} — ${u.email}`, String(u.id))));
        cadastro.value = cadastroAnterior;
        const anterior = pessoas.value;
        pessoas.replaceChildren(new Option('Selecione uma pessoa', ''));
        diretorio.forEach(p => pessoas.add(new Option(`${p.name} — ${p.email}`, p.id)));
        pessoas.value = anterior;
        locais.replaceChildren();
        usuarios.forEach(u => {
            const tr = document.createElement('tr');
            [u.name, u.email, u.perfil, u.sgq_user_id ? 'Vinculado' : 'Pendente', u.ativo ? 'Ativo' : 'Desativado'].forEach(texto => {
                const td = document.createElement('td'); td.textContent = texto; tr.appendChild(td);
            });
            const td = tr.lastElementChild;
            const botao = document.createElement('button'); botao.type = 'button'; botao.className = 'btn btn-secondary'; botao.textContent = u.ativo ? 'Desativar acesso ao CI' : 'Ativar acesso ao CI';
            botao.addEventListener('click', async () => {
                botao.disabled = true;
                try {
                    await json(`/api/usuarios/${u.id}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ativo: u.ativo ? 'false' : 'true' }) });
                    status.textContent = 'Acesso ao CI atualizado para as duas formas de entrada. Cadastro do SGQ preservado.';
                    await carregar();
                } catch (error) { status.textContent = error.message; botao.disabled = false; }
            });
            td.appendChild(botao); locais.appendChild(tr);
        });
    }
    pessoas.addEventListener('change', selecionar);
    cadastro.addEventListener('change', () => {
        const local = usuarios.find(u => String(u.id) === cadastro.value);
        document.getElementById('perfilSgq').value = local?.possui_senha_local ? local.perfil : 'USER_PADRAO';
        document.getElementById('perfilSgq').disabled = !local?.possui_senha_local;
        if (local) document.getElementById('empresaSgq').value = local.empresa;
    });
    document.getElementById('formAcessoSgq').addEventListener('submit', async event => {
        event.preventDefault();
        const button = event.currentTarget.querySelector('button[type="submit"]'); button.disabled = true;
        try {
            const result = await json('/api/usuarios/acesso-sgq', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ sgqUserId: pessoas.value, localUserId: cadastro.value ? Number(cadastro.value) : null, perfil: document.getElementById('perfilSgq').value, empresa: document.getElementById('empresaSgq').value }) });
            status.textContent = result.message; await carregar();
        } catch (error) { status.textContent = error.message; }
        finally { button.disabled = false; }
    });
    carregar().catch(error => { status.textContent = error.message; });
})();
