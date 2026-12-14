// Copy this controller into the SGQ project. It is excluded from the CI application build.
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using GestaoDeQualidade.Areas.Identity.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace GestaoDeQualidade.Controllers;

[ApiController]
[Route("api/controle-interno/auth")]
public sealed class ControleInternoAuthController(UserManager<AGEVAPUser> users, IConfiguration configuration,
    IMemoryCache cache, IWebHostEnvironment environment) : ControllerBase
{
    private static readonly object Gate = new();
    private sealed record Grant(string UserId, string Stamp, string Challenge, string Callback, DateTimeOffset ExpiresAt);
    public sealed record RedeemInput(string Code, string Verifier, string Callback);
    private static string Key(string code) => "ci-sso:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
    private static bool Token(string? value) => Regex.IsMatch(value ?? "", "^[A-Za-z0-9_-]{43}$");

    private bool Trusted()
    {
        var secret = configuration["ControleInterno:SharedSecret"];
        var supplied = Request.Headers["X-CI-Integration-Key"].ToString();
        return secret?.Length >= 32 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(supplied));
    }

    private string? CallbackUrl()
    {
        if (!Uri.TryCreate(configuration["ControleInterno:PublicUrl"], UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || !(uri.Scheme == "https" || (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
                && configuration.GetValue<bool>("ControleInterno:AllowLoopbackHttp") && uri.IsLoopback && uri.Scheme == "http")) return null;
        return uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath.TrimEnd('/') + "/auth/sgq/retorno";
    }

    private async Task<AGEVAPUser?> Active(string id)
    {
        var user = await users.FindByIdAsync(id);
        return user != null && user.Ativado && !await users.IsLockedOutAsync(user) ? user : null;
    }

    private static object Identity(AGEVAPUser user) => new
    {
        id = user.Id, name = user.Nome ?? user.UserName ?? user.Email, email = user.Email,
        emailVerified = user.EmailConfirmed, securityStamp = user.SecurityStamp
    };

    [Authorize]
    [HttpGet("sso/authorize")]
    public async Task<IActionResult> AuthorizeCi(string state, string challenge, string callback)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var expected = CallbackUrl();
        if (expected == null || string.IsNullOrWhiteSpace(configuration["ControleInterno:SharedSecret"])) return StatusCode(503);
        if (callback != expected || !Token(state) || !Token(challenge)) return BadRequest();
        var subject = users.GetUserId(User);
        var user = subject == null ? null : await Active(subject);
        if (user?.SecurityStamp == null) return Unauthorized();
        // The SGQ login completes its normal password, lockout and MFA flow before issuing this cookie.
        var authentication = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (!authentication.Succeeded
            || authentication.Principal?.FindFirst(users.Options.ClaimsIdentity.UserIdClaimType)?.Value != user.Id
            || authentication.Principal?.FindFirst(users.Options.ClaimsIdentity.SecurityStampClaimType)?.Value != user.SecurityStamp)
            return Unauthorized("A sessão do SGQ precisa ser renovada. Entre novamente no SGQ.");
        var expires = authentication.Properties?.ExpiresUtc ?? DateTimeOffset.UtcNow.AddHours(8);
        if (expires <= DateTimeOffset.UtcNow) return Unauthorized();
        var code = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        cache.Set(Key(code), new Grant(user.Id, user.SecurityStamp, challenge, expected, expires), TimeSpan.FromMinutes(2));
        return Redirect(QueryHelpers.AddQueryString(expected, new Dictionary<string, string?> { ["code"] = code, ["state"] = state }));
    }

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [HttpPost("sso/redeem")]
    public async Task<IActionResult> Redeem(RedeemInput input)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Trusted() || !Token(input.Code) || !Token(input.Verifier) || input.Callback != CallbackUrl()) return Unauthorized();
        Grant? grant;
        lock (Gate)
        {
            if (!cache.TryGetValue(Key(input.Code), out grant) || grant == null || grant.Callback != input.Callback
                || grant.Challenge != WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(input.Verifier)))) return Unauthorized();
            cache.Remove(Key(input.Code));
        }
        var user = await Active(grant.UserId);
        if (user == null || user.SecurityStamp != grant.Stamp || grant.ExpiresAt <= DateTimeOffset.UtcNow) return Unauthorized();
        return Ok(new { identity = Identity(user), expiresAt = grant.ExpiresAt });
    }

    [AllowAnonymous]
    [HttpGet("session")]
    public async Task<IActionResult> Session()
    {
        Response.Headers.CacheControl = "no-store";
        if (!Trusted()) return Unauthorized();
        var id = Request.Headers["X-CI-User-Id"].ToString();
        var stamp = Request.Headers["X-CI-Security-Stamp"].ToString();
        if (id.Length is < 1 or > 128 || stamp.Length is < 1 or > 256) return Unauthorized();
        var user = await Active(id);
        return user == null || user.SecurityStamp != stamp ? Unauthorized() : Ok(Identity(user));
    }

    [AllowAnonymous]
    [HttpGet("directory")]
    public async Task<IActionResult> Directory()
    {
        Response.Headers.CacheControl = "no-store";
        if (!Trusted()) return Unauthorized();
        var people = await users.Users.AsNoTracking().Where(u => u.Ativado)
            .Select(u => new { u.Id, u.Nome, u.UserName, u.Email, u.EmailConfirmed, u.LockoutEnabled, u.LockoutEnd }).ToListAsync();
        var now = DateTimeOffset.UtcNow;
        return Ok(people.Where(u => !u.LockoutEnabled || u.LockoutEnd == null || u.LockoutEnd <= now)
            .Select(u => new { id = u.Id, name = u.Nome ?? u.UserName ?? u.Email, email = u.Email, emailVerified = u.EmailConfirmed }).OrderBy(u => u.name));
    }
}
