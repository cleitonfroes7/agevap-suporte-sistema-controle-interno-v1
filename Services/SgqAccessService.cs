using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using versaoCsharp.Data;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public sealed class SgqAccessService(AppDbContext db, ISgqClient client, IOptions<SgqAuthOptions> options)
{
    public SgqAuthOptions Options => options.Value;
    public bool Enabled => Options.Enabled;
    public bool Configured => Options.Configured;

    public Task<IReadOnlyList<SgqPerson>> DirectoryAsync(CancellationToken ct = default) => client.DirectoryAsync(ct);

    public async Task<Usuario?> ResolveAsync(SgqIdentity identity, CancellationToken ct = default)
    {
        var user = await db.Usuarios.AsTracking().SingleOrDefaultAsync(u => u.SgqUserId == identity.Id, ct);
        if (user == null)
        {
            var email = identity.Email.Trim().ToLowerInvariant();
            var matches = await db.Usuarios.AsTracking().Where(u => u.Email.Trim().ToLower() == email).ToListAsync(ct);
            if (matches.Count > 1) throw new InvalidOperationException("Há cadastros locais conflitantes. Solicite a conferência do administrador.");
            user = matches.SingleOrDefault();
            if (user != null)
            {
                if (user.SgqUserId != null || !identity.EmailVerified)
                    throw new InvalidOperationException("Esta conta precisa de vínculo administrativo com o SGQ antes do primeiro acesso.");
                if (!user.Ativo) return null;
                user.SgqUserId = identity.Id;
            }
            else
            {
                user = NewUser(new(identity.Id, identity.Name, identity.Email, identity.EmailVerified));
                db.Usuarios.Add(user);
            }
        }
        if (!user.Ativo) return null;
        await UpdateIdentity(user, new(identity.Id, identity.Name, identity.Email, identity.EmailVerified), ct);
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<Usuario> GrantAsync(string sgqId, string perfil, string? empresa, int? operatorId, CancellationToken ct = default, int? localUserId = null)
    {
        if (!PerfisAcesso.Todos.Contains(perfil)) throw new InvalidOperationException("Perfil inválido para o Controle Interno.");
        var person = (await client.DirectoryAsync(ct)).SingleOrDefault(p => p.Id == sgqId)
            ?? throw new InvalidOperationException("Selecione um usuário ativo do diretório SGQ.");
        var email = person.Email.Trim().ToLowerInvariant();
        var matches = await db.Usuarios.AsTracking().Where(u => u.SgqUserId == sgqId || u.Email.Trim().ToLower() == email).ToListAsync(ct);
        if (matches.Count > 1) throw new InvalidOperationException("Vínculo conflitante: confira os cadastros locais antes de continuar.");
        var user = matches.SingleOrDefault();
        if (localUserId.HasValue)
        {
            var selected = await db.Usuarios.AsTracking().SingleOrDefaultAsync(u => u.Id == localUserId.Value, ct)
                ?? throw new InvalidOperationException("Cadastro local não encontrado.");
            if (user != null && user.Id != selected.Id) throw new InvalidOperationException("A identidade ou o e-mail já pertence a outro cadastro local.");
            user = selected;
        }
        if (user?.SgqUserId != null && user.SgqUserId != sgqId) throw new InvalidOperationException("A conta local já está vinculada a outra identidade SGQ.");
        if (user != null && operatorId.HasValue && user.Id == operatorId.Value && perfil != PerfisAcesso.UserAdm) throw new InvalidOperationException("Preserve seu próprio perfil de administrador.");
        if ((user == null || !AuthService.TemSenhaLocal(user)) && perfil != PerfisAcesso.UserPadrao)
            throw new InvalidOperationException("Contas que utilizam somente o SGQ recebem acesso de usuário comum.");
        if (user == null) { user = NewUser(person); db.Usuarios.Add(user); }
        user.SgqUserId = sgqId;
        user.Perfil = perfil;
        user.Empresa = AuthService.NormalizarEmpresa(empresa, person.Email);
        user.Ativo = true; // Explicit administrative grant, never automatic reactivation during login.
        await UpdateIdentity(user, person, ct);
        await db.SaveChangesAsync(ct);
        return user;
    }

    private static Usuario NewUser(SgqPerson identity) => new()
    {
        SgqUserId = identity.Id,
        Login = "sgq-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.Id)))[..32].ToLowerInvariant(),
        // Random, unusable placeholder. SGQ mode never validates local passwords.
        Senha = "external:" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        Perfil = PerfisAcesso.UserPadrao, Empresa = AuthService.InferirEmpresaPorEmail(identity.Email), Ativo = true
    };

    private async Task UpdateIdentity(Usuario user, SgqPerson identity, CancellationToken ct)
    {
        var email = identity.Email.Trim();
        if (await db.Usuarios.AnyAsync(u => u.Id != user.Id && u.Email == email, ct))
            throw new InvalidOperationException("O e-mail do SGQ conflita com outro cadastro local. Solicite a conferência do administrador.");
        user.Email = email;
        user.Name = identity.Name.Trim()[..Math.Min(100, identity.Name.Trim().Length)];
    }
}
