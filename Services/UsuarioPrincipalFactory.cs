using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public static class UsuarioPrincipalFactory
{
    public const string VersaoSessaoClaim = "versao_sessao";
    public const string SgqIdClaim = "sgq_user_id";
    public const string SgqStampClaim = "sgq_stamp";

    public static bool UsaSgq(ClaimsPrincipal principal) =>
        principal.HasClaim(c => c.Type == SgqIdClaim || c.Type == SgqStampClaim);

    public static string VersaoSessao(Usuario usuario)
    {
        // Changes to credentials or account permissions invalidate previously issued cookies.
        var campos = new List<string>
        {
            usuario.Senha, usuario.Perfil, usuario.Empresa, usuario.Login, usuario.Email, usuario.Name
        };
        if (usuario.SgqUserId != null) campos.Add(usuario.SgqUserId);
        var dados = JsonSerializer.Serialize(campos);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dados)));
    }

    public static ClaimsPrincipal Criar(Usuario usuario, string? sgqStamp = null)
    {
        if (sgqStamp != null && string.IsNullOrWhiteSpace(usuario.SgqUserId))
            throw new InvalidOperationException("A sessão SGQ exige uma identidade vinculada.");
        var perfil = sgqStamp == null ? usuario.Perfil : PerfisAcesso.UserPadrao;
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Name),
            new Claim("login", usuario.Login),
            new Claim(ClaimTypes.Email, usuario.Email),
            new Claim("perfil", perfil),
            new Claim("empresa", usuario.Empresa),
            new Claim(ClaimTypes.Role, perfil),
            new Claim(VersaoSessaoClaim, VersaoSessao(usuario))
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        if (sgqStamp != null && usuario.SgqUserId != null)
        {
            identity.AddClaim(new Claim(SgqIdClaim, usuario.SgqUserId));
            identity.AddClaim(new Claim(SgqStampClaim, sgqStamp));
        }
        return new ClaimsPrincipal(identity);
    }
}
