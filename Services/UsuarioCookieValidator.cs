using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;
using versaoCsharp.Models;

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
        // A local session stays local even when the account is linked to SGQ.
        // An SGQ session never becomes a local session during an outage or when SSO is disabled.
        if (UsuarioPrincipalFactory.UsaSgq(context.Principal!))
        {
            context.Properties.AllowRefresh = false;
            var sgqId = context.Principal?.FindFirstValue(UsuarioPrincipalFactory.SgqIdClaim);
            var stamp = context.Principal?.FindFirstValue(UsuarioPrincipalFactory.SgqStampClaim);
            try
            {
                if (access?.Enabled != true || sgqId == null || stamp == null || usuario.SgqUserId != sgqId
                    || !context.Principal!.IsInRole(PerfisAcesso.UserPadrao)
                    || context.Principal.FindAll(ClaimTypes.Role).Any(c => c.Value != PerfisAcesso.UserPadrao)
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
