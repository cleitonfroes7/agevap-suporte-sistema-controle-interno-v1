using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using versaoCsharp.Models;
using versaoCsharp.Services;

namespace versaoCsharp.Controllers;

[Authorize(Roles = PerfisAcesso.UserAdm)]
public sealed class RelatorioController(RelatorioService relatorios, RelatorioDocumentoService documentos,
    ILogger<RelatorioController> logger) : Controller
{
    [HttpGet("/api/relatorios")]
    public async Task<IActionResult> Gerar([FromQuery] int dias = 30, [FromQuery] string? modalidade = null,
        CancellationToken cancellationToken = default, [FromQuery] bool todoPeriodo = false,
        [FromQuery] string? area = null, [FromQuery] string? contrato = null)
    {
        Response.Headers.CacheControl = "no-store";
        if (!ModelState.IsValid || dias is < 1 or > 3650)
            return BadRequest(new { message = "Informe um período entre 1 e 3650 dias." });
        return Json(await relatorios.GerarAsync(dias, modalidade, cancellationToken, todoPeriodo, area, contrato));
    }

    [HttpGet("/api/relatorios/documento")]
    [HttpGet("/api/relatorios/pdf")]
    public async Task<IActionResult> Documento([FromQuery] int dias = 30, [FromQuery] string? modalidade = null,
        [FromQuery] string tipo = "geral", [FromQuery] bool todoPeriodo = false,
        [FromQuery] string? area = null, [FromQuery] string? contrato = null, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (!ModelState.IsValid || dias is < 1 or > 3650 || tipo is not ("geral" or "nao-conformidades" or "cronoanalitico"))
            return BadRequest(new { message = "Informe um período e um tipo de relatório válidos." });
        var dados = await relatorios.GerarAsync(dias, modalidade, cancellationToken, todoPeriodo, area, contrato);
        var modelo = documentos.Modelo(dados, tipo, User);
        if (!Request.Path.Value!.EndsWith("/pdf", StringComparison.Ordinal))
            return PartialView("~/Views/Dashboard/_RelatorioDocumento.cshtml", modelo);
        var html = await documentos.RenderAsync(ControllerContext, modelo);
        try
        {
            var pdf = await documentos.PdfAsync(html, cancellationToken);
            return File(pdf, "application/pdf", $"controle-interno-{tipo}-{dados.GeradoEm:yyyyMMdd}.pdf");
        }
        catch (Microsoft.Playwright.PlaywrightException exception)
        {
            logger.LogError(exception, "Falha ao gerar PDF do relatório de acompanhamento");
            return StatusCode(503, new { message = "Não foi possível preparar o PDF. Tente novamente ou use Imprimir na prévia do relatório." });
        }
    }
}
