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
            return;
        }
        var access = context.HttpContext.RequestServices.GetService<SgqAccessService>();
        if (access?.Enabled == true)
        {
            var sgqId = context.Principal?.FindFirstValue(UsuarioPrincipalFactory.SgqIdClaim);
            var stamp = context.Principal?.FindFirstValue(UsuarioPrincipalFactory.SgqStampClaim);
            try
            {
                if (sgqId == null || stamp == null || usuario.SgqUserId != sgqId
                    || await context.HttpContext.RequestServices.GetRequiredService<ISgqClient>().SessionAsync(sgqId, stamp, context.HttpContext.RequestAborted) == null)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
            catch (versaoCsharp.Models.SgqUnavailableException)
            {
                // Reject this request without falling back to a local password or erasing the cookie on a transient outage.
                context.HttpContext.Items["sgq_indisponivel"] = true;
                context.RejectPrincipal();
            }
        }
    }
}
