using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Playwright;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public sealed class RelatorioDocumentoService(IWebHostEnvironment environment, IRazorViewEngine views,
    ITempDataDictionaryFactory tempData, IConfiguration configuration)
{
    private static readonly SemaphoreSlim PdfGate = new(1, 1);

    public RelatorioDocumento Modelo(RelatorioResultado dados, string tipo, ClaimsPrincipal user)
    {
        var empresa = user.FindFirstValue("empresa")?.ToUpperInvariant();
        var emitente = EmpresasAcesso.Todas.Contains(empresa) ? empresa! : "Controle Interno";
        if (emitente == "AGEGOIAS") emitente = "AGEGOIÁS";
        var logos = new[] { ("AGEVAP", "logo_agevap.jpeg"), ("AGEDOCE", "logo_agedoce.png"),
            ("AGEGRANDE", "logo_agegrande.png"), ("AGEGOIÁS", "logo_agegoias.png") }
            .Select(l => new RelatorioLogo(l.Item1, "data:image/" + (l.Item2.EndsWith("jpeg") ? "jpeg" : "png") + ";base64,"
                + Convert.ToBase64String(File.ReadAllBytes(Path.Combine(environment.WebRootPath, "static", l.Item2))))).ToList();
        return new(dados, tipo, emitente, user.FindFirstValue(ClaimTypes.Name) ?? "Usuário do sistema", logos);
    }

    public async Task<string> RenderAsync(ControllerContext context, RelatorioDocumento model)
    {
        var result = views.GetView(null, "~/Views/Dashboard/_RelatorioDocumento.cshtml", false);
        if (!result.Success) throw new InvalidOperationException("Modelo de relatório indisponível.");
        using var writer = new StringWriter();
        var viewData = new ViewDataDictionary<RelatorioDocumento>(new EmptyModelMetadataProvider(), context.ModelState) { Model = model };
        await result.View.RenderAsync(new ViewContext(context, result.View, viewData,
            tempData.GetTempData(context.HttpContext), writer, new HtmlHelperOptions()));
        return writer.ToString();
    }

    public async Task<byte[]> PdfAsync(string document, CancellationToken cancellationToken = default)
    {
        await PdfGate.WaitAsync(cancellationToken);
        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true, ExecutablePath = configuration["RelatorioPdf:ExecutablePath"], Timeout = 30000
            });
            await using var context = await browser.NewContextAsync(new BrowserNewContextOptions { JavaScriptEnabled = false });
            // The document contains embedded logos and CSS only. No external request is necessary.
            await context.RouteAsync("**/*", route => route.AbortAsync());
            var page = await context.NewPageAsync();
            var css = await File.ReadAllTextAsync(Path.Combine(environment.WebRootPath, "static", "style_relatorio_documento.css"), cancellationToken);
            await page.SetContentAsync("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><title>Relatório de acompanhamento</title><style>"
                + css + "</style></head><body>" + document + "</body></html>", new PageSetContentOptions { WaitUntil = WaitUntilState.Load, Timeout = 15000 });
            return await page.PdfAsync(new PagePdfOptions
            {
                Format = "A4", PreferCSSPageSize = true, PrintBackground = true, DisplayHeaderFooter = true,
                HeaderTemplate = "<span></span>",
                FooterTemplate = "<div style=\"font:9px Arial;color:#64748b;width:100%;padding:0 12mm;display:flex;justify-content:space-between\"><span>CONTROLE INTERNO · Acompanhamento das contratações</span><span><span class=\"pageNumber\"></span> / <span class=\"totalPages\"></span></span></div>"
            }).WaitAsync(cancellationToken);
        }
        finally { PdfGate.Release(); }
    }
}
