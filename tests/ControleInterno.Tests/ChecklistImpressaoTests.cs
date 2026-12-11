using System.Reflection;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ChecklistImpressaoTests
{
    [Theory]
    [InlineData("conforme")]
    [InlineData("nao_conforme")]
    [InlineData("")]
    public void PdfMantemAnaliseJuridicaDoChecklistSemEmitirManifestacaoAutomatica(string analise)
    {
        var request = new ChecklistPdfService.ChecklistPdfRequest(
            1, "12345.123456/2026", "dispensa", "AGEDOCE - Gerência Técnica", "Gestor de teste",
            "ANA_035_25", "11/12/2026", "Responsável de teste", false, null, null,
            [new(1, "19 - ANÁLISE JURÍDICA", "11/12/2026", "123")],
            [new(1, "19.2 O número do processo está correto?", analise, "Conferir número", "Informação divergente")]);
        var renderer = typeof(ChecklistPdfService).GetMethod("GerarHtml", BindingFlags.Static | BindingFlags.NonPublic)!;
        var html = Assert.IsType<string>(renderer.Invoke(null, [request]));

        Assert.DoesNotContain("Manifestação da Assessoria Jurídica", html);
        Assert.DoesNotContain("A Assessoria Jurídica atesta", html);
        Assert.DoesNotContain("óbices jurídicos", html);
        Assert.Contains("Parecer Controle Interno", html);
        Assert.Contains("19 - ANÁLISE JURÍDICA", System.Net.WebUtility.HtmlDecode(html));
        Assert.Contains("12345.123456/2026", html);
        Assert.Contains("Responsável de teste", System.Net.WebUtility.HtmlDecode(html));
    }
}
