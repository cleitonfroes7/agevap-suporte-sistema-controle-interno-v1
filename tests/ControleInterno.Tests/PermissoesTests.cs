using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using versaoCsharp.Controllers;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class PermissoesTests(PermissoesAppFixture app) : IClassFixture<PermissoesAppFixture>
{
    [Theory]
    [InlineData(PerfisAcesso.UserAdm, true)]
    [InlineData(PerfisAcesso.UserCi, false)]
    [InlineData(PerfisAcesso.UserPadrao, false)]
    public async Task MenuOrganogramaFicaSomenteNaAdministracaoDoAdm(string perfil, bool administrador)
    {
        using var client = app.Client(perfil);
        var html = await client.GetStringAsync("/DASHBOARD-CONF");
        var operacao = Regex.Match(html, "data-sidebar-group=\"operacao\"[\\s\\S]*?</details>").Value;
        var administracao = Regex.Match(html, "data-sidebar-group=\"administracao\"[\\s\\S]*?</details>").Value;
        Assert.DoesNotContain("href=\"/Organograma\"", operacao);
        Assert.Equal(administrador, administracao.Contains("href=\"/Organograma\""));
        Assert.Equal(administrador, administracao.Contains("href=\"/novo-usuario\""));
        Assert.Equal(administrador, html.Contains("href=\"/Organograma\""));
        var analise = Regex.Match(html, "data-sidebar-group=\"analise\"[\\s\\S]*?</details>").Value;
        foreach (var rota in new[] { "/DASHBOARD-EXECUTIVO", "/TELA-RELATORIO" })
        {
            Assert.DoesNotContain($"href=\"{rota}\"", analise);
            Assert.Equal(administrador, administracao.Contains($"href=\"{rota}\""));
            Assert.Equal(administrador, html.Contains($"href=\"{rota}\""));
        }
        Assert.Equal(perfil != PerfisAcesso.UserPadrao, operacao.Contains("href=\"/TELA-LISTA-PROCESSO\""));
        Assert.Equal(perfil != PerfisAcesso.UserPadrao, operacao.Contains("href=\"/TELA-LISTA-CHECKLIST\""));
    }

    [Theory]
    [InlineData(PerfisAcesso.UserCi)]
    [InlineData(PerfisAcesso.UserPadrao)]
    [InlineData("anonimo")]
    public async Task EnderecoDiretoEApiDoOrganogramaNaoPodemSerAcessadosSemAdm(string perfil)
    {
        using var client = app.Client(perfil);
        var esperado = perfil == "anonimo" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden;
        var rotas = new[]
        {
            (HttpMethod.Get, "/Organograma"),
            (HttpMethod.Get, "/api/organograma/funcionarios?unidade_id=ger-administrativa"),
            (HttpMethod.Post, "/api/organograma/funcionarios"),
            (HttpMethod.Put, "/api/organograma/funcionarios/1"),
            (HttpMethod.Delete, "/api/organograma/funcionarios/1"),
            (HttpMethod.Get, "/novo-usuario"),
            (HttpMethod.Post, "/novo-usuario"),
            (HttpMethod.Delete, "/api/usuarios/2")
        };
        foreach (var (metodo, rota) in rotas)
        {
            using var request = new HttpRequestMessage(metodo, rota);
            using var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == esperado, $"{perfil}: {metodo} {rota} retornou {response.StatusCode}");
        }
    }

    [Fact]
    public async Task AdmConsultaOrganogramaEMenuMarcaSuaPaginaAtiva()
    {
        using var client = app.Client(PerfisAcesso.UserAdm);
        var html = await client.GetStringAsync("/Organograma");
        var administracao = Regex.Match(html, "data-sidebar-group=\"administracao\"[\\s\\S]*?</details>").Value;
        Assert.Contains("class=\"sidebar__nav-link active\" title=\"Organograma\"", administracao);
        var catalogo = Regex.Match(html, @"const nodes = (\[.*?\]);", RegexOptions.Singleline);
        Assert.True(catalogo.Success);
        using var estrutura = JsonDocument.Parse(catalogo.Groups[1].Value);
        Assert.Equal(OrganogramaEstruturaCatalog.Nos.Count, estrutura.RootElement.GetArrayLength());
        Assert.Contains(estrutura.RootElement.EnumerateArray(), n => n.GetProperty("id").GetString() == "dir-planejamento"
            && n.GetProperty("title").GetString() == "Diretoria de Planejamento e Ações Estratégicas");
        using var response = await client.GetAsync("/api/organograma/funcionarios?unidade_id=ger-administrativa");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"success\":true", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AlteracoesDoOrganogramaExigemAntiforgeryMesmoParaAdm()
    {
        using var client = app.Client(PerfisAcesso.UserAdm);
        foreach (var metodo in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
        {
            var rota = "/api/organograma/funcionarios" + (metodo == HttpMethod.Post ? "" : "/1");
            using var request = new HttpRequestMessage(metodo, rota)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Theory]
    [InlineData(PerfisAcesso.UserAdm)]
    [InlineData(PerfisAcesso.UserCi)]
    [InlineData(PerfisAcesso.UserPadrao)]
    [InlineData("anonimo")]
    public async Task DashboardsEOperacaoMantemSuasPermissoes(string perfil)
    {
        using var client = app.Client(perfil);
        foreach (var rota in new[] { "/DASHBOARD-CONF", "/DASHBOARD-CRONO", "/FluxoArvore" })
        {
            using var response = await client.GetAsync(rota);
            Assert.Equal(perfil == "anonimo" ? HttpStatusCode.Unauthorized : HttpStatusCode.OK, response.StatusCode);
        }
        foreach (var rota in new[] { "/TELA-LISTA-PROCESSO", "/TELA-LISTA-CHECKLIST", "/novo-checklist", "/api/processos", "/api/checklists" })
        {
            using var response = await client.GetAsync(rota);
            var esperado = perfil == "anonimo" ? HttpStatusCode.Unauthorized
                : perfil == PerfisAcesso.UserPadrao ? HttpStatusCode.Forbidden : HttpStatusCode.OK;
            Assert.True(response.StatusCode == esperado, $"{perfil}: GET {rota} retornou {response.StatusCode}");
        }
    }

    [Theory]
    [InlineData(PerfisAcesso.UserAdm)]
    [InlineData(PerfisAcesso.UserCi)]
    [InlineData(PerfisAcesso.UserPadrao)]
    [InlineData("anonimo")]
    public async Task ExecutivoERelatoriosExigemAdmNasPaginasEApis(string perfil)
    {
        using var client = app.Client(perfil);
        var esperado = perfil == "anonimo" ? HttpStatusCode.Unauthorized
            : perfil == PerfisAcesso.UserAdm ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
        foreach (var rota in new[]
        {
            "/DASHBOARD-EXECUTIVO", "/TELA-RELATORIO", "/api/dashboard/executivo",
            "/api/relatorios", "/api/relatorios/documento"
        })
        {
            using var response = await client.GetAsync(rota);
            Assert.True(response.StatusCode == esperado, $"{perfil}: GET {rota} retornou {response.StatusCode}");
        }

        // O periodo invalido testa a autorizacao do PDF sem iniciar o navegador.
        using var pdf = await client.GetAsync("/api/relatorios/pdf?dias=-1");
        Assert.Equal(perfil == PerfisAcesso.UserAdm ? HttpStatusCode.BadRequest : esperado, pdf.StatusCode);
    }

    [Theory]
    [InlineData(PerfisAcesso.UserAdm, "/DASHBOARD-CONF")]
    [InlineData(PerfisAcesso.UserCi, "/DASHBOARD-CONF")]
    [InlineData(PerfisAcesso.UserPadrao, "/DASHBOARD-CONF")]
    [InlineData("anonimo", "/login")]
    public async Task EntradaInicialDirecionaCadaPerfilSemExigirPermissaoDeOperacao(string perfil, string destino)
    {
        using var client = app.Client(perfil);
        using var response = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(destino, response.Headers.Location?.OriginalString);
    }
}

// Este host usa apenas SQLite em memoria. A autenticacao de teste existe somente neste projeto.
public sealed class PermissoesAppFixture : IAsyncLifetime
{
    private readonly DatabaseFixture database = new();
    private WebApplication? application;
    private Uri? address;

    public HttpClient Client(string perfil)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Test-Perfil", perfil);
        return client;
    }

    public async Task InitializeAsync()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "versaoCsharp.csproj")))
            root = root.Parent ?? throw new InvalidOperationException("Raiz do projeto nao encontrada.");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = root.FullName,
            ApplicationName = typeof(ViewController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(database.Db);
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<ProcessoService>();
        builder.Services.AddScoped<ChecklistService>();
        builder.Services.AddScoped<ChecklistPdfService>();
        builder.Services.AddScoped<ExecutivoService>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<RelatorioService>();
        builder.Services.AddScoped<RelatorioDocumentoService>();
        builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
            .AddApplicationPart(typeof(ViewController).Assembly);
        builder.Services.AddAuthentication("Teste").AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Teste", _ => { });
        builder.Services.AddAuthorization();
        application = builder.Build();
        application.UseRouting();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        application.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await application.StartAsync();
        address = new Uri(application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
    }

    public async Task DisposeAsync()
    {
        if (application != null) await application.DisposeAsync();
        database.Dispose();
    }

    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var perfil = Request.Headers["X-Test-Perfil"].ToString();
            if (!PerfisAcesso.Todos.Contains(perfil)) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Name, "Teste"),
                new Claim(ClaimTypes.Role, perfil), new Claim("perfil", perfil), new Claim("empresa", "AGEVAP")
            }, "Teste");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Teste")));
        }
    }
}
