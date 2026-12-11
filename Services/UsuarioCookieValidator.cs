using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;

namespace versaoCsharp.Services;

public static class UsuarioCookieValidator
{
    public static async Task ValidarAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var idValido = int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id);
        var usuario = idValido
            ? await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, context.HttpContext.RequestAborted)
            : null;
        var versao = context.Principal?.FindFirstValue(UsuarioPrincipalFactory.VersaoSessaoClaim);

        if (usuario is null || !usuario.Ativo ||
            !string.Equals(versao, UsuarioPrincipalFactory.VersaoSessao(usuario), StringComparison.Ordinal))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
