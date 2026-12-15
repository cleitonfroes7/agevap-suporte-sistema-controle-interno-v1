using System.Reflection;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ChecklistImpressaoTests
{
    [Theory]
    [InlineData("conforme", "Conforme")]
    [InlineData("nao_conforme", "Não Conforme")]
    [InlineData("", "Em preenchimento")]
    [InlineData("nao_se_aplica", "")]
    public void PdfResumeElementoSemImprimirSubitensMesmoComNup(string analise, string status)
    {
        var request = new ChecklistPdfService.ChecklistPdfRequest(
            1, "12345/2026", "ato-convocatorio", "Área", "Gestor", "ANA_035_25",
            "15/12/2026", "Responsável", false, null, null,
            [new(1, "28 - AVISO DE SELEÇÃO", "15/12/2026", "NUP-ELEMENTO")],
            [new(1, "28.1 Pergunta interna", analise, "Corrigir documento", "Documento incompleto", "NUP-SUBITEM")],
            "AGEDOCE", "2026-12-14-agedoce-ato-v2:AGEDOCE");
        var renderer = typeof(ChecklistPdfService).GetMethod("GerarHtml", BindingFlags.Static | BindingFlags.NonPublic)!;
        var html = System.Net.WebUtility.HtmlDecode(Assert.IsType<string>(renderer.Invoke(null, [request])));
        var detalhes = html.Split("Detalhamento por Elemento</div>")[1].Split("<div class=\"print-block-keep\">")[0];

        Assert.DoesNotContain("28.1 Pergunta interna", html);
        Assert.DoesNotContain("NUP-SUBITEM", html);
        if (analise == "nao_se_aplica")
        {
            Assert.DoesNotContain("elem-card", detalhes);
            return;
        }
        Assert.Contains("28 - AVISO DE SELEÇÃO", detalhes);
        Assert.Contains("NUP-ELEMENTO", detalhes);
        Assert.Contains(status, detalhes);
        Assert.Equal(analise == "nao_conforme", detalhes.Contains("Corrigir documento"));
        Assert.Equal(analise == "", detalhes.Contains("item(ns) sem resposta"));
        Assert.Equal(analise == "nao_conforme", html.Contains("Tratativa pendente."));
        Assert.Equal(analise == "conforme", html.Contains("Recomendamos o prosseguimento"));
    }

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
