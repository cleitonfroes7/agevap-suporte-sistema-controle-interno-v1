using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using GestaoDeQualidade.Areas.Identity.Data;
using GestaoDeQualidade.Controllers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using versaoCsharp.Controllers;
using versaoCsharp.Data;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class SgqAuthTests(SgqAppFixture app) : IClassFixture<SgqAppFixture>
{
    [Fact]
    public async Task CookieSgqComStampAntigoNaoEmiteNovaAutorizacao()
    {
        var id = await app.CentralUser();
        using var client = app.Client();
        var start = await client.GetAsync("/auth/sgq/iniciar");
        using var request = new HttpRequestMessage(HttpMethod.Get, start.Headers.Location);
        request.Headers.Add("X-Test-Sgq-Id", id);
        request.Headers.Add("X-Test-Sgq-Stamp", "stamp-anterior-a-troca-de-senha");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task LoginUnicoCriaUsuarioPadraoSemCopiarPerfilAdminDaOrigem()
    {
        var id = await app.CentralUser();
        using var client = app.Client();
        var response = await app.Login(client, id);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = app.Db();
        var user = await db.Usuarios.SingleAsync(u => u.SgqUserId == id);
        Assert.Equal(PerfisAcesso.UserPadrao, user.Perfil);
        Assert.StartsWith("external:", user.Senha);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/usuario-atual")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/dashboard/executivo")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/relatorios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/usuarios/diretorio-sgq")).StatusCode);
    }

    [Fact]
    public async Task VinculoVerificadoPreservaIdPerfilHistoricoESenhaLocalExistentes()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email, verified: true);
        var localId = await app.LocalUser(email, PerfisAcesso.UserCi);
        using var client = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.Login(client, id)).StatusCode);
        Assert.Equal(PerfisAcesso.UserPadrao, app.CurrentTicket().Principal.FindFirstValue(ClaimTypes.Role));
        await using var db = app.Db();
        var user = await db.Usuarios.SingleAsync(u => u.Id == localId);
        Assert.Equal(id, user.SgqUserId);
        Assert.Equal(PerfisAcesso.UserCi, user.Perfil);
        Assert.Equal("hash-local-preservado", user.Senha);
        Assert.Single(await db.Usuarios.Where(u => u.Email == email).ToListAsync());
    }

    [Fact]
    public async Task EmailNaoVerificadoNaoApropriaCadastroLocalExistente()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email, verified: false);
        var localId = await app.LocalUser(email, PerfisAcesso.UserAdm);
        using var client = app.Client();
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Login(client, id)).StatusCode);
        await using var db = app.Db();
        Assert.Null((await db.Usuarios.SingleAsync(u => u.Id == localId)).SgqUserId);
    }

    [Theory]
    [InlineData("desativado")]
    [InlineData("senha")]
    [InlineData("bloqueado")]
    public async Task AlteracaoNoSgqRevogaSessaoLocal(string mudanca)
    {
        var id = await app.CentralUser();
        using var client = app.Client(); await app.Login(client, id);
        await app.ChangeCentral(id, user =>
        {
            if (mudanca == "desativado") user.Ativado = false;
            if (mudanca == "senha") user.SecurityStamp = Guid.NewGuid().ToString();
            if (mudanca == "bloqueado") { user.LockoutEnabled = true; user.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/usuario-atual")).StatusCode);
    }

    [Fact]
    public async Task IndisponibilidadeNaoLiberaAcessoNemApagaCookieValido()
    {
        var id = await app.CentralUser();
        using var client = app.Client(); await app.Login(client, id);
        app.Outage = true;
        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/usuario-atual")).StatusCode); }
        finally { app.Outage = false; }
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/usuario-atual")).StatusCode);
    }

    [Fact]
    public async Task LoginMistoMantemFormularioLocalEBotaoSgq()
    {
        using var client = app.Client();
        var html = await client.GetStringAsync("/login");
        Assert.Contains("Entrar com o SGQ", html);
        Assert.Contains("type=\"password\"", html);
        Assert.DoesNotContain(app.Secret, html);
        using var scope = app.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<AuthService>().AutenticarAsync("admin@example.com", "qualquer"));
    }

    [Fact]
    public async Task MesmaContaMantemAdministradorLocalMasSgqRecebeSomentePerfilComum()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var centralId = await app.CentralUser(email);
        var localId = await app.PasswordUser(email, PerfisAcesso.UserAdm);
        using var local = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.LocalLogin(local, email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await local.GetAsync("/api/usuarios/diretorio-sgq")).StatusCode);
        using var central = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.Login(central, centralId)).StatusCode);
        Assert.Equal(PerfisAcesso.UserPadrao, app.CurrentTicket().Principal.FindFirstValue(ClaimTypes.Role));
        var current = await central.GetFromJsonAsync<JsonElement>("/api/usuario-atual");
        Assert.Equal(localId, current.GetProperty("usuario").GetProperty("id").GetInt32());
        Assert.Equal(PerfisAcesso.UserPadrao, current.GetProperty("usuario").GetProperty("perfil").GetString());
        foreach (var path in new[] { "/novo-usuario", "/acessos-sgq", "/api/usuarios/diretorio-sgq", "/api/dashboard/executivo", "/api/relatorios" })
            Assert.Equal(HttpStatusCode.Forbidden, (await central.GetAsync(path)).StatusCode);
        await using (var db = app.Db()) Assert.Equal(PerfisAcesso.UserAdm, (await db.Usuarios.SingleAsync(u => u.Id == localId)).Perfil);
        using var again = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.LocalLogin(again, email)).StatusCode);
        Assert.Equal(PerfisAcesso.UserAdm, app.CurrentTicket().Principal.FindFirstValue(ClaimTypes.Role));
    }

    [Fact]
    public async Task FalhaNoSgqNaoInterrompeSessaoLocalNemSeuLogin()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email);
        await app.PasswordUser(email, PerfisAcesso.UserCi);
        using var central = app.Client(); await app.Login(central, id);
        using var local = app.Client(); await app.LocalLogin(local, email);
        app.Outage = true;
        try
        {
            var calls = app.SessionRequests;
            Assert.Equal(HttpStatusCode.OK, (await local.GetAsync("/api/usuario-atual")).StatusCode);
            Assert.Equal(calls, app.SessionRequests);
            using var another = app.Client();
            Assert.Equal(HttpStatusCode.Redirect, (await app.LocalLogin(another, email)).StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await central.GetAsync("/api/usuario-atual")).StatusCode);
        }
        finally { app.Outage = false; }
    }

    [Fact]
    public async Task DesativacaoNoCiBloqueiaAsDuasFormasDeEntrada()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email);
        var localId = await app.PasswordUser(email, PerfisAcesso.UserCi);
        using var central = app.Client(); await app.Login(central, id);
        using var local = app.Client(); await app.LocalLogin(local, email);
        await using (var db = app.Db()) { var user = await db.Usuarios.AsTracking().SingleAsync(u => u.Id == localId); user.Ativo = false; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.Unauthorized, (await central.GetAsync("/api/usuario-atual")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await local.GetAsync("/api/usuario-atual")).StatusCode);
        using var freshLocal = app.Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.LocalLogin(freshLocal, email)).StatusCode);
        using var freshSgq = app.Client();
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Login(freshSgq, id)).StatusCode);
    }

    [Fact]
    public async Task SessaoSgqNaoPodeTrocarSenhaLocalNemPromoverSeuPerfil()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email);
        var localId = await app.PasswordUser(email, PerfisAcesso.UserAdm);
        using var central = app.Client(); await app.Login(central, id);
        var token = await Csrf(central);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/usuarios/" + localId)
        { Content = JsonContent.Create(new { senha = "Nova-senha-indevida-2026!", perfil = PerfisAcesso.UserAdm }) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        Assert.Equal(HttpStatusCode.BadRequest, (await central.SendAsync(request)).StatusCode);
        using var local = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.LocalLogin(local, email)).StatusCode);
    }

    [Fact]
    public async Task ContaCriadaSomentePeloSgqNaoRecebeSenhaLocalOuPerfilElevado()
    {
        var id = await app.CentralUser();
        using var central = app.Client(); await app.Login(central, id);
        await using var db = app.Db();
        var user = await db.Usuarios.SingleAsync(u => u.SgqUserId == id);
        var auth = new AuthService(db);
        Assert.Null(await auth.AutenticarAsync(user.Email, user.Senha));
        await Assert.ThrowsAsync<InvalidOperationException>(() => auth.AtualizarUsuarioAsync(user.Id, new() { ["senha"] = "Senha-indevida-2026!" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => auth.AtualizarUsuarioAsync(user.Id, new() { ["perfil"] = PerfisAcesso.UserAdm }));
        using var scope = app.Services.CreateScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<SgqAccessService>().GrantAsync(id, PerfisAcesso.UserAdm, "AGEVAP", null));
    }

    [Fact]
    public async Task DesativarOpcaoSgqRevogaSomenteSessoesSgq()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email);
        await app.PasswordUser(email, PerfisAcesso.UserCi);
        using var central = app.Client(); await app.Login(central, id);
        using var local = app.Client(); await app.LocalLogin(local, email);
        var config = app.Services.GetRequiredService<IOptions<SgqAuthOptions>>().Value;
        config.Enabled = false;
        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await central.GetAsync("/api/usuario-atual")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await local.GetAsync("/api/usuario-atual")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await local.GetAsync("/auth/sgq/retorno")).StatusCode);
            var html = await local.GetStringAsync("/login");
            Assert.Contains("type=\"password\"", html);
            Assert.DoesNotContain("href=\"/auth/sgq/iniciar\"", html);
        }
        finally { config.Enabled = true; }
    }

    [Fact]
    public async Task CookieSgqAntigoComPerfilElevadoERecusado()
    {
        using var client = app.Client(); await app.Login(client, SgqAppFixture.AdminSubject);
        var ticket = app.CurrentTicket();
        var identity = (ClaimsIdentity)ticket.Principal.Identity!;
        identity.RemoveClaim(identity.FindFirst(ClaimTypes.Role)!);
        identity.AddClaim(new Claim(ClaimTypes.Role, PerfisAcesso.UserAdm));
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        app.LastCookies!.Add(client.BaseAddress!, new Cookie(options.Cookie.Name!, options.TicketDataFormat.Protect(ticket), "/"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/usuario-atual")).StatusCode);
    }

    [Fact]
    public async Task SenhaLocalPodeSerAlteradaAposEntrarLocalmenteSemAlterarSenhaSgq()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var centralId = await app.CentralUser(email);
        var localId = await app.PasswordUser(email, PerfisAcesso.UserCi);
        using var central = app.Client(); await app.Login(central, centralId);
        using var local = app.Client(); await app.LocalLogin(local, email);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/usuarios/" + localId)
        { Content = JsonContent.Create(new { senha = "Nova-senha-local-valida-2026!" }) };
        request.Headers.Add("X-CSRF-TOKEN", await Csrf(local));
        Assert.Equal(HttpStatusCode.OK, (await local.SendAsync(request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await local.GetAsync("/api/usuario-atual")).StatusCode);
        await using var db = app.Db();
        var auth = new AuthService(db);
        Assert.Null(await auth.AutenticarAsync(email, SgqAppFixture.LocalPassword));
        Assert.Equal(localId, (await auth.AutenticarAsync(email, "Nova-senha-local-valida-2026!"))!.Id);
        using var anotherSgq = app.Client();
        Assert.Equal(HttpStatusCode.Redirect, (await app.Login(anotherSgq, centralId)).StatusCode);
        Assert.Equal(PerfisAcesso.UserPadrao, app.CurrentTicket().Principal.FindFirstValue(ClaimTypes.Role));
    }

    [Fact]
    public async Task StateAlteradoImpedeLoginERedirecionamentoExternoEIgnorado()
    {
        var id = await app.CentralUser();
        using var client = app.Client();
        var callback = await app.Authorize(client, id, "https://example.org/fora");
        var query = QueryHelpers.ParseQuery(callback.Query);
        var alterado = QueryHelpers.AddQueryString(callback.GetLeftPart(UriPartial.Path), new Dictionary<string, string?>
        { ["code"] = query["code"], ["state"] = new string('x', 43) });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(alterado)).StatusCode);
        using var outro = app.Client();
        Assert.Equal("/DASHBOARD-CONF", (await app.Login(outro, id, "https://example.org/fora")).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CodigoConsumidoNaoPodeSerReutilizado()
    {
        var id = await app.CentralUser();
        using var client = app.Client();
        var callback = await app.Authorize(client, id);
        var cookie = app.LastCookies!.GetCookies(callback)["ci-sgq-correlation"]!.Value;
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(callback)).StatusCode);
        app.LastCookies.Add(callback, new Cookie("ci-sgq-correlation", cookie, "/auth/sgq/retorno"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(callback)).StatusCode);
    }

    [Fact]
    public async Task DiretorioExigeChavePropriaENaoRetornaHashOuStamp()
    {
        using var client = app.Client();
        var path = "/api/controle-interno/auth/directory";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-CI-Integration-Key", app.Secret);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("securityStamp", json);
        Assert.DoesNotContain("passwordHash", json);
    }

    [Fact]
    public async Task GestoresVemDoDiretorioCentralMesmoSemCadastroLocal()
    {
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var id = await app.CentralUser(email);
        using var client = app.Client(); await app.LocalLogin(client, "admin@example.com");
        var json = await client.GetStringAsync("/api/processos/funcionarios");
        Assert.Contains(email, json);
        await using var db = app.Db();
        Assert.False(await db.Usuarios.AnyAsync(u => u.SgqUserId == id));
    }

    [Fact]
    public async Task DesativacaoLocalNaoPodeSerContornadaComNovaAutenticacaoCentral()
    {
        var id = await app.CentralUser();
        using var client = app.Client(); await app.Login(client, id);
        await using (var db = app.Db()) { var user = await db.Usuarios.AsTracking().SingleAsync(u => u.SgqUserId == id); user.Ativo = false; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/usuario-atual")).StatusCode);
        using var novo = app.Client();
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Login(novo, id)).StatusCode);
    }

    private static async Task<string> Csrf(HttpClient client)
    {
        var html = await client.GetStringAsync("/login");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    [Fact]
    public async Task VinculoAdministrativoTrataEmailDiferenteSemDuplicarPessoaOuApagarHistorico()
    {
        var localId = await app.LocalUser(Guid.NewGuid().ToString("N") + "@antigo.example.com", PerfisAcesso.UserCi);
        var centralId = await app.CentralUser(verified: false);
        using var client = app.Client(); await app.LocalLogin(client, "admin@example.com");
        var token = await Csrf(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/acesso-sgq")
        { Content = JsonContent.Create(new { sgqUserId = centralId, localUserId = localId, perfil = PerfisAcesso.UserCi, empresa = "AGEDOCE" }) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
        await using var db = app.Db();
        var user = await db.Usuarios.SingleAsync(u => u.Id == localId);
        Assert.Equal(centralId, user.SgqUserId);
        Assert.Equal("hash-local-preservado", user.Senha);
        Assert.Equal(PerfisAcesso.UserCi, user.Perfil);
        Assert.Single(await db.Usuarios.Where(u => u.SgqUserId == centralId).ToListAsync());
    }

    [Fact]
    public async Task GerenciamentoNaoAmpliaExpiracaoDaSessaoCentralEExigeAntiforgery()
    {
        using var client = app.Client(); await app.Login(client, SgqAppFixture.AdminSubject);
        var original = app.CurrentTicket().Properties.ExpiresUtc;
        var token = await Csrf(client);
        var current = await client.GetFromJsonAsync<JsonElement>("/api/usuario-atual");
        var path = "/api/usuarios/" + current.GetProperty("usuario").GetProperty("id").GetInt32();
        using (var semToken = await client.PutAsJsonAsync(path, new { }))
            Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Put, path)
        { Content = JsonContent.Create(new { }) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
        Assert.Equal(original, app.CurrentTicket().Properties.ExpiresUtc);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/usuario-atual")).StatusCode);
    }

    [Theory]
    [InlineData("http://sgq.example.com", "https://ci.example.com")]
    [InlineData("https://user:password@sgq.example.com", "https://ci.example.com")]
    [InlineData("https://sgq.example.com", "https://ci.example.com/?retorno=outro")]
    public void ConfiguracaoRecusaHttpExternoCredenciaisNaUrlERetornoAmbiguo(string source, string target)
    {
        var options = new SgqAuthOptions { Enabled = true, BaseUrl = source, PublicUrl = target, SharedSecret = new string('a', 64) };
        Assert.Throws<InvalidOperationException>(() => options.Validate(false));
    }
}

public sealed class SgqFixtureDb(DbContextOptions<SgqFixtureDb> options) : IdentityDbContext<AGEVAPUser>(options);

public sealed class SgqAppFixture : IAsyncLifetime
{
    public const string AdminSubject = "central-admin";
    public const string LocalPassword = "Senha-local-de-teste-2026!";
    public string Secret { get; } = new('k', 64);
    public bool Outage { get; set; }
    public int SessionRequests;
    public CookieContainer? LastCookies { get; private set; }
    private readonly SqliteConnection ciConnection = new("Data Source=:memory:");
    private readonly SqliteConnection sgqConnection = new("Data Source=:memory:");
    private WebApplication application = null!;
    private Uri address = null!;
    private DbContextOptions<AppDbContext> ciOptions = null!;
    public IServiceProvider Services => application.Services;
    public AuthenticationTicket CurrentTicket()
    {
        var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        return options.TicketDataFormat.Unprotect(LastCookies!.GetCookies(address)[options.Cookie.Name!]!.Value)!;
    }
    public AppDbContext Db() => new(ciOptions);
    public HttpClient Client()
    {
        LastCookies = new CookieContainer();
        return new(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = LastCookies }) { BaseAddress = address };
    }
    public async Task InitializeAsync()
    {
        ciConnection.Open(); sgqConnection.Open();
        ciOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(ciConnection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "versaoCsharp.csproj"))) root = root.Parent!;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = root.FullName, ApplicationName = typeof(AuthController).Assembly.GetName().Name, EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0"); builder.Logging.ClearProviders();
        var config = new SgqAuthOptions { Enabled = true, SharedSecret = Secret, AllowLoopbackHttp = true };
        builder.Configuration["ControleInterno:SharedSecret"] = Secret;
        builder.Configuration["ControleInterno:AllowLoopbackHttp"] = "true";
        builder.Services.AddSingleton<IOptions<SgqAuthOptions>>(Options.Create(config));
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(ciConnection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));
        builder.Services.AddDbContext<SgqFixtureDb>(o => o.UseSqlite(sgqConnection));
        builder.Services.AddIdentityCore<AGEVAPUser>().AddEntityFrameworkStores<SgqFixtureDb>();
        builder.Services.AddMemoryCache(); builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<SgqAccessService>(); builder.Services.AddScoped<AuthService>(); builder.Services.AddScoped<ProcessoService>();
        builder.Services.AddHttpClient<ISgqClient, SgqClient>().ConfigurePrimaryHttpMessageHandler(() => new OutageHandler(this));
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
        builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
            .AddApplicationPart(typeof(AuthController).Assembly).AddApplicationPart(typeof(ControleInternoAuthController).Assembly);
        builder.Services.AddAuthentication(o => { o.DefaultScheme = "Router"; o.DefaultChallengeScheme = "Router"; })
            .AddPolicyScheme("Router", "Router", o => o.ForwardDefaultSelector = context => context.Request.Path.StartsWithSegments("/api/controle-interno") ? IdentityConstants.ApplicationScheme : CookieAuthenticationDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, CentralCookieHandler>(IdentityConstants.ApplicationScheme, _ => { })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, o =>
            {
                o.SlidingExpiration = true;
                o.Events.OnValidatePrincipal = UsuarioCookieValidator.ValidarAsync;
                o.Events.OnRedirectToLogin = context => { context.Response.StatusCode = context.HttpContext.Items.ContainsKey("sgq_indisponivel") ? 503 : 401; return Task.CompletedTask; };
                o.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
            });
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter("login", rule => { rule.PermitLimit = 1000; rule.Window = TimeSpan.FromMinutes(1); }));
        application = builder.Build();
        application.UseRouting(); application.UseRateLimiter(); application.UseAuthentication(); application.UseAuthorization();
        application.MapControllers(); application.MapControllerRoute("default", "{controller=Auth}/{action=Login}/{id?}");
        await application.StartAsync();
        address = new Uri(application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
        config.BaseUrl = address.ToString().TrimEnd('/'); config.PublicUrl = config.BaseUrl; config.Validate(true);
        builder.Configuration["ControleInterno:PublicUrl"] = config.PublicUrl;
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SgqFixtureDb>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
        await CentralUser("admin@example.com", subject: AdminSubject);
        await using var db = Db();
        var admin = await new AuthService(db).CriarUsuarioAsync("Admin CI", "admin", "admin@example.com", LocalPassword, PerfisAcesso.UserAdm);
        admin.SgqUserId = AdminSubject;
        await db.SaveChangesAsync();
    }
    public async Task<string> CentralUser(string? email = null, bool verified = true, string? subject = null)
    {
        using var scope = Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<AGEVAPUser>>();
        var id = subject ?? Guid.NewGuid().ToString("N");
        email ??= id + "@example.com";
        var result = await manager.CreateAsync(new() { Id = id, Nome = "Pessoa SGQ", UserName = email, Email = email, EmailConfirmed = verified, Ativado = true, LockoutEnabled = true });
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(',', result.Errors.Select(e => e.Description)));
        return id;
    }
    public async Task<int> LocalUser(string email, string role)
    {
        await using var db = Db();
        var user = new Usuario { Name = "Histórico local", Email = email, Login = Guid.NewGuid().ToString("N"), Perfil = role, Senha = "hash-local-preservado" };
        db.Usuarios.Add(user); await db.SaveChangesAsync(); return user.Id;
    }
    public async Task<int> PasswordUser(string email, string role)
    {
        await using var db = Db();
        return (await new AuthService(db).CriarUsuarioAsync("Conta local de teste", Guid.NewGuid().ToString("N"), email, LocalPassword, role)).Id;
    }
    public async Task<HttpResponseMessage> LocalLogin(HttpClient client, string email)
    {
        var html = await client.GetStringAsync("/login");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/login")
        { Content = new FormUrlEncodedContent(new Dictionary<string,string> { ["email"] = email, ["password"] = LocalPassword }) };
        request.Headers.Add("X-CSRF-TOKEN", WebUtility.HtmlDecode(token));
        return await client.SendAsync(request);
    }
    public async Task ChangeCentral(string id, Action<AGEVAPUser> change)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SgqFixtureDb>();
        var user = await db.Users.SingleAsync(u => u.Id == id); change(user); await db.SaveChangesAsync();
    }
    public async Task<Uri> Authorize(HttpClient client, string id, string? next = null)
    {
        var start = await client.GetAsync("/auth/sgq/iniciar?returnUrl=" + Uri.EscapeDataString(next ?? "/DASHBOARD-CONF"));
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Get, start.Headers.Location);
        request.Headers.Add("X-Test-Sgq-Id", id);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!;
    }
    public async Task<HttpResponseMessage> Login(HttpClient client, string id, string? next = null) => await client.GetAsync(await Authorize(client, id, next));
    public async Task DisposeAsync() { await application.DisposeAsync(); ciConnection.Dispose(); sgqConnection.Dispose(); }
    private sealed class OutageHandler(SgqAppFixture app) : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false })
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/session"))
            {
                Interlocked.Increment(ref app.SessionRequests);
                if (app.Outage) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }
            return base.SendAsync(request, ct);
        }
    }
    private sealed class CentralCookieHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var id = Request.Headers["X-Test-Sgq-Id"].ToString();
            if (id.Length == 0) return AuthenticateResult.NoResult();
            var manager = Context.RequestServices.GetRequiredService<UserManager<AGEVAPUser>>();
            var user = await manager.FindByIdAsync(id);
            var stamp = Request.Headers["X-Test-Sgq-Stamp"].FirstOrDefault() ?? user?.SecurityStamp ?? "missing";
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, "Admin"), new Claim(manager.Options.ClaimsIdentity.SecurityStampClaimType, stamp)], Scheme.Name));
            return AuthenticateResult.Success(new AuthenticationTicket(principal, new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) }, Scheme.Name));
        }
    }
}
