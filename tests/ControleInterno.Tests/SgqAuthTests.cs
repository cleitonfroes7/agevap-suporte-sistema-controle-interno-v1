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
    public async Task SenhaLocalNaoFuncionaNoModoSgqENaoHaCampoDeSenhaNaTela()
    {
        using var client = app.Client();
        var html = await client.GetStringAsync("/login");
        Assert.Contains("Entrar com SGQ", html);
        Assert.DoesNotContain("type=\"password\"", html);
        Assert.DoesNotContain(app.Secret, html);
        using var scope = app.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<AuthService>().AutenticarAsync("admin@example.com", "qualquer"));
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
        using var client = app.Client(); await app.Login(client, SgqAppFixture.AdminSubject);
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
        var html = await client.GetStringAsync("/novo-usuario");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    [Fact]
    public async Task VinculoAdministrativoTrataEmailDiferenteSemDuplicarPessoaOuApagarHistorico()
    {
        var localId = await app.LocalUser(Guid.NewGuid().ToString("N") + "@antigo.example.com", PerfisAcesso.UserCi);
        var centralId = await app.CentralUser(verified: false);
        using var client = app.Client(); await app.Login(client, SgqAppFixture.AdminSubject);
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
        using (var semToken = await client.PostAsJsonAsync("/api/usuarios/acesso-sgq", new { sgqUserId = SgqAppFixture.AdminSubject, perfil = PerfisAcesso.UserAdm, empresa = "AGEVAP" }))
            Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/usuarios/acesso-sgq")
        { Content = JsonContent.Create(new { sgqUserId = SgqAppFixture.AdminSubject, perfil = PerfisAcesso.UserAdm, empresa = "AGEVAP" }) };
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
    public string Secret { get; } = new('k', 64);
    public bool Outage { get; set; }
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
                o.SlidingExpiration = false;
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
        db.Usuarios.Add(new() { SgqUserId = AdminSubject, Name = "Admin CI", Email = "admin@example.com", Login = "admin", Senha = "hash-local-preservado", Perfil = PerfisAcesso.UserAdm });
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
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            app.Outage && request.RequestUri!.AbsolutePath.EndsWith("/session") ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)) : base.SendAsync(request, ct);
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
