using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class SessaoTests
{
    [Theory]
    [InlineData("ativo")]
    [InlineData("senha")]
    [InlineData("perfil")]
    [InlineData("empresa")]
    [InlineData("excluido")]
    [InlineData("cookie-antigo")]
    [InlineData("valida")]
    public async Task CookieERevalidadoContraOEstadoAtualDaConta(string alteracao)
    {
        using var fixture = new DatabaseFixture();
        var usuario = new Usuario { Login = "teste", Email = "teste@example.com", Senha = "hash-inicial", Perfil = PerfisAcesso.UserAdm };
        fixture.Db.Usuarios.Add(usuario);
        await fixture.Db.SaveChangesAsync();
        var principal = UsuarioPrincipalFactory.Criar(usuario);
        switch (alteracao)
        {
            case "ativo": usuario.Ativo = false; break;
            case "senha": usuario.Senha = "outro-hash"; break;
            case "perfil": usuario.Perfil = PerfisAcesso.UserPadrao; break;
            case "empresa": usuario.Empresa = EmpresasAcesso.Agegoias; break;
            case "excluido": fixture.Db.Usuarios.Remove(usuario); break;
            case "cookie-antigo":
                var identity = (System.Security.Claims.ClaimsIdentity)principal.Identity!;
                identity.RemoveClaim(identity.FindFirst(UsuarioPrincipalFactory.VersaoSessaoClaim)!);
                break;
        }
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(fixture.Db);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        using var provider = services.BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = provider };
        var scheme = new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));
        var context = new CookieValidatePrincipalContext(http, scheme, new CookieAuthenticationOptions(),
            new AuthenticationTicket(principal, CookieAuthenticationDefaults.AuthenticationScheme));
        await UsuarioCookieValidator.ValidarAsync(context);
        Assert.Equal(alteracao == "valida", context.Principal is not null);
    }
}
