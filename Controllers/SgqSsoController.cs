using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using versaoCsharp.Models;
using versaoCsharp.Services;

namespace versaoCsharp.Controllers;

[AllowAnonymous]
public sealed class SgqSsoController(SgqAccessService access, ISgqClient client, IDataProtectionProvider protection, TimeProvider clock) : Controller
{
    private const string StateCookie = "ci-sgq-correlation";
    private const string CallbackPath = "/auth/sgq/retorno";
    private sealed record Correlation(string State, string Verifier, string Next, DateTimeOffset CreatedAt);
    private IDataProtector Protector => protection.CreateProtector("ci-sgq-sso-correlation-v1");
    private static string Random() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private CookieOptions Cookie() => new()
    {
        HttpOnly = true, Secure = new Uri(access.Options.PublicUrl).Scheme == "https",
        SameSite = SameSiteMode.Lax, Path = CallbackPath, IsEssential = true, MaxAge = TimeSpan.FromMinutes(3)
    };

    [HttpGet("/auth/sgq/iniciar")]
    [EnableRateLimiting("login")]
    public IActionResult Start([FromQuery] string? returnUrl)
    {
        if (!access.Enabled) return NotFound();
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var next = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/DASHBOARD-CONF";
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(next);
        var state = Random();
        var verifier = Random();
        Response.Cookies.Append(StateCookie, Protector.Protect(JsonSerializer.Serialize(new Correlation(state, verifier, next, clock.GetUtcNow()))), Cookie());
        var target = QueryHelpers.AddQueryString(access.Options.BaseUrl.TrimEnd('/') + "/api/controle-interno/auth/sso/authorize", new Dictionary<string, string?>
        {
            ["state"] = state, ["challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["callback"] = access.Options.Callback
        });
        return Redirect(target);
    }

    [HttpGet(CallbackPath)]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Callback([FromQuery] string? code, [FromQuery] string? state, CancellationToken ct)
    {
        if (!access.Enabled) return NotFound();
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var cookie = Request.Cookies[StateCookie];
        Response.Cookies.Delete(StateCookie, Cookie());
        if (cookie == null || !Regex.IsMatch(code ?? "", "^[A-Za-z0-9_-]{43}$") || !Regex.IsMatch(state ?? "", "^[A-Za-z0-9_-]{43}$"))
            return BadRequest("Login SGQ inválido ou expirado. Reinicie o acesso.");
        Correlation? correlation;
        try { correlation = JsonSerializer.Deserialize<Correlation>(Protector.Unprotect(cookie)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException) { return BadRequest("Reinicie o login pelo SGQ."); }
        if (correlation == null || clock.GetUtcNow() - correlation.CreatedAt > TimeSpan.FromMinutes(3)
            || correlation.CreatedAt > clock.GetUtcNow() || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state!), Encoding.ASCII.GetBytes(correlation.State)))
            return BadRequest("Login SGQ inválido ou expirado. Reinicie o acesso.");
        try
        {
            var grant = await client.RedeemAsync(code!, correlation.Verifier, ct);
            if (grant == null) return Unauthorized("A sessão do SGQ não está mais válida. Entre novamente.");
            var user = await access.ResolveAsync(grant.Identity, ct);
            if (user == null) return StatusCode(403, "O acesso a este aplicativo está desativado. Consulte o administrador.");
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, UsuarioPrincipalFactory.Criar(user, grant.Identity.SecurityStamp),
                new AuthenticationProperties
                {
                    IsPersistent = false, AllowRefresh = false,
                    ExpiresUtc = grant.ExpiresAt < clock.GetUtcNow().AddHours(8) ? grant.ExpiresAt : clock.GetUtcNow().AddHours(8)
                });
            return LocalRedirect(Url.IsLocalUrl(correlation.Next) ? correlation.Next : "/DASHBOARD-CONF");
        }
        catch (SgqUnavailableException ex) { return StatusCode(503, ex.Message); }
        catch (InvalidOperationException ex) { return StatusCode(403, ex.Message); }
    }
}
