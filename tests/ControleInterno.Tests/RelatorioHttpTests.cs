using System.Net;
using versaoCsharp.Models;
using Xunit;

namespace ControleInterno.Tests;

public sealed class RelatorioHttpTests(PermissoesAppFixture app) : IClassFixture<PermissoesAppFixture>
{
    [Theory]
    [InlineData(PerfisAcesso.UserAdm)]
    [InlineData(PerfisAcesso.UserCi)]
    [InlineData(PerfisAcesso.UserPadrao)]
    public async Task DocumentoMantemAcessoDosRelatoriosEEmbarcaAsQuatroLogos(string perfil)
    {
        using var client = app.Client(perfil);
        var response = await client.GetAsync("/api/relatorios/documento?todoPeriodo=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("class=\"ci-report\"", html);
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(html, "src=\"data:image/").Count);
        Assert.DoesNotContain("<script", html);
    }

    [Theory]
    [InlineData("/api/relatorios")]
    [InlineData("/api/relatorios/documento")]
    [InlineData("/api/relatorios/pdf")]
    public async Task GeracaoExigeLoginEValidaPeriodo(string rota)
    {
        using var anonimo = app.Client("anonimo");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(rota)).StatusCode);
        using var adm = app.Client(PerfisAcesso.UserAdm);
        Assert.Equal(HttpStatusCode.BadRequest, (await adm.GetAsync(rota + "?dias=-1")).StatusCode);
    }

    [Fact]
    public async Task DocumentoRejeitaTipoDesconhecido()
    {
        using var client = app.Client(PerfisAcesso.UserAdm);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/relatorios/documento?tipo=inexistente")).StatusCode);
    }

    [Fact]
    public async Task FiltrosSaoEscapadosNoDocumentoEPeriodoVazioContinuaImprimivel()
    {
        using var client = app.Client(PerfisAcesso.UserAdm);
        var html = await client.GetStringAsync("/api/relatorios/documento?area=" + Uri.EscapeDataString("<script>alert(1)</script>"));
        Assert.DoesNotContain("<script", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("Nenhum checklist", html);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "class=\"ci-report__sheet\""));
    }
}
