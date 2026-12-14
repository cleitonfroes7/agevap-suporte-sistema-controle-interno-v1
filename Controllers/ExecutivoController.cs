using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using versaoCsharp.Models;
using versaoCsharp.Services;

namespace versaoCsharp.Controllers;

[Authorize(Roles = PerfisAcesso.UserAdm)]
public sealed class ExecutivoController(ExecutivoService executivo) : Controller
{
    [HttpGet("/DASHBOARD-EXECUTIVO")]
    public IActionResult Index() => View("~/Views/Dashboard/DASHBOARD-EXECUTIVO.cshtml");

    [HttpGet("/api/dashboard/executivo")]
    public async Task<IActionResult> Dados([FromQuery] string? area, [FromQuery] string? modalidade,
        [FromQuery] DateTime? inicio, [FromQuery] DateTime? fim, [FromQuery] string? contrato, [FromQuery] string? situacao, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!ModelState.IsValid || (inicio.HasValue && fim.HasValue && inicio.Value.Date > fim.Value.Date) || fim?.Year == 9999)
            return BadRequest(new { message = "Informe um período válido: o início deve ser anterior ou igual ao fim." });
        if (!string.IsNullOrWhiteSpace(situacao) && situacao is not ("concluido" or "em_preenchimento"))
            return BadRequest(new { message = "Informe uma situação válida." });
        return Json(await executivo.ObterAsync(area, modalidade, inicio, fim, cancellationToken, contrato, situacao));
    }
}
