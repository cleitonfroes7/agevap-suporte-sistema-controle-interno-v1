using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using versaoCsharp.Controllers;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class AuditoriaTests
{
    [Fact]
    public async Task DistribuicaoCompletaRetornaTodasAsCategoriasSemLimiteDoRanking()
    {
        using var fixture = new DatabaseFixture();
        var checklist = await fixture.ChecklistAsync();
        var item = await fixture.Db.Itens.AsTracking().SingleAsync();
        item.Analise = "nao_conforme"; item.Categoria = "Categoria 00";
        for (var n = 1; n < 60; n++) fixture.Db.Itens.Add(new() { ChecklistId = checklist.Id, ElementoId = item.ElementoId,
            Pergunta = "Verificação", Analise = "nao_conforme", Categoria = $"Categoria {n:00}" });
        await fixture.Db.SaveChangesAsync();
        var controller = new DashboardController(fixture.Db, NullLogger<DashboardController>.Instance);
        var ranking = Assert.IsType<JsonResult>(await controller.TopCategoriasNaoConformidades(top: 1));
        using var rankingJson = JsonDocument.Parse(JsonSerializer.Serialize(ranking.Value));
        Assert.Single(rankingJson.RootElement.EnumerateArray());
        var all = Assert.IsType<JsonResult>(await controller.TopCategoriasNaoConformidades(top: 1, todas: true));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(all.Value));
        Assert.Equal(60, json.RootElement.GetArrayLength());
        Assert.Equal(60, json.RootElement.EnumerateArray().Sum(c => c.GetProperty("total_nao_conformidades").GetInt32()));
        Assert.All(json.RootElement.EnumerateArray(), c => Assert.Equal(60, c.GetProperty("total_nc_recorte").GetInt32()));
    }

    [Fact]
    public async Task IncidenciaEConfirmacoesContamChecklistsDistintosNoRecorteDosItens()
    {
        using var fixture = new DatabaseFixture();
        for (var n = 0; n < 4; n++) await fixture.ChecklistAsync();
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[0].AjustesConfirmados = true;
        var itens = await fixture.Db.Itens.AsTracking().OrderBy(i => i.Id).ToListAsync();
        itens[0].Analise = "nao_conforme"; itens[0].Categoria = "Documento";
        itens[1].Analise = "nao_conforme"; itens[1].Categoria = "Prazo";
        itens[2].Analise = "conforme"; itens[3].Analise = "nao_se_aplica";
        fixture.Db.Itens.Add(new() { ChecklistId = checks[0].Id, ElementoId = itens[0].ElementoId, Pergunta = "Outra", Analise = "nao_conforme", Categoria = "Documento" });
        await fixture.Db.SaveChangesAsync();
        var controller = new DashboardController(fixture.Db, NullLogger<DashboardController>.Instance);
        var response = Assert.IsType<JsonResult>(await controller.TaxaConformidade(null, null, null, null, null, null));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(response.Value));
        Assert.Equal(3, json.RootElement.GetProperty("checklists_avaliados").GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("checklists_com_nc").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("checklists_com_confirmacao").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("checklists_sem_confirmacao").GetInt32());
        var filtered = Assert.IsType<JsonResult>(await controller.TaxaConformidade(null, null, null, "Documento", null, null));
        using var filteredJson = JsonDocument.Parse(JsonSerializer.Serialize(filtered.Value));
        Assert.Equal(1, filteredJson.RootElement.GetProperty("checklists_com_nc").GetInt32());
        var top = Assert.IsType<JsonResult>(await controller.TopCategoriasNaoConformidades(top: 1));
        using var topJson = JsonDocument.Parse(JsonSerializer.Serialize(top.Value));
        Assert.Equal(3, topJson.RootElement[0].GetProperty("total_nc_recorte").GetInt32());
        Assert.Equal(2, topJson.RootElement[0].GetProperty("total_nao_conformidades").GetInt32());
    }

    [Fact]
    public void ContratosNormalizamCodigosSemConfundirTransposicao()
    {
        var contratos = ContratoGestaoCatalog.Extrair("ANA 036/25, ANA_036_25; INEA_069_22_TRANSP | INEA 069/22");
        Assert.Equal(3, contratos.Count);
        Assert.Contains("INEA_069_22", contratos);
        Assert.Contains("INEA_069_22_TRANSP", contratos);
        Assert.Equal("INEA 069/22 · TRANSP", ContratoGestaoCatalog.Rotulo("INEA_069_22_TRANSP"));
    }

    [Fact]
    public async Task ContratosSaoVinculosSemDuplicarOTotalGeralEFiltramCodigoExato()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(completo: true);
        await fixture.ChecklistAsync(completo: true);
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[0].Competencia = "INEA_069_22, ANA_036_25";
        checks[0].Status = "concluido";
        checks[1].Competencia = "INEA_069_22_TRANSP";
        await fixture.Db.SaveChangesAsync();
        var service = new ExecutivoService(fixture.Db);
        var all = await service.ObterAsync(null, null, null, null);
        Assert.Equal(2, all.Resumo.Checklists);
        Assert.Equal(3, all.Analises.Contratos.Sum(c => c.Checklists));
        Assert.Equal(1, all.Resumo.MultiplosContratos);
        Assert.Equal(1, (await service.ObterAsync(null, null, null, null, contrato: "INEA 069/22")).Resumo.Checklists);
        Assert.Equal(1, (await service.ObterAsync(null, null, null, null, situacao: "concluido")).Resumo.Checklists);
        Assert.Equal(2, all.Resumo.Conformes);
        Assert.Equal(2, all.Resumo.TotalItens);
    }

    [Fact]
    public async Task ContratoAusenteUsaProcessoENuncaInfereComiteOuArea()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        var check = await fixture.Db.Checklists.AsTracking().SingleAsync();
        check.Competencia = "";
        var process = await fixture.Db.Processos.AsTracking().SingleAsync();
        process.Competencia = "ANA_036_25";
        await fixture.Db.SaveChangesAsync();
        var result = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        Assert.Equal("Área não informada", Assert.Single(result.Registros).Area);
        Assert.Equal("ANA_036_25", Assert.Single(result.Registros[0].Contratos));
        Assert.Equal(0, result.Resumo.SemContrato);
    }

    [Fact]
    public async Task ParetoSomaCategoriasAteCemSemUsarBaseDeConformesComoDenominador()
    {
        using var fixture = new DatabaseFixture();
        var check = await fixture.ChecklistAsync();
        var item = await fixture.Db.Itens.AsTracking().SingleAsync();
        item.Analise = "nao_conforme"; item.Categoria = "Documento";
        fixture.Db.Itens.Add(new() { ChecklistId = check.Id, ElementoId = item.ElementoId, Pergunta = "Outra", Analise = "nao_conforme", Categoria = "Prazo" });
        fixture.Db.Itens.Add(new() { ChecklistId = check.Id, ElementoId = item.ElementoId, Pergunta = "Correta", Analise = "conforme" });
        await fixture.Db.SaveChangesAsync();
        var result = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        Assert.Equal(50, result.Analises.Categorias[0].Participacao);
        Assert.Equal(100, result.Analises.Categorias[^1].Acumulado);
        Assert.All(result.Analises.Categorias, c => Assert.Single(c.Ids));
        Assert.Equal(33.33, result.Resumo.TaxaConformidade);
    }

    [Fact]
    public async Task CronoDistingueProcessosDeChecklists()
    {
        using var fixture = new DatabaseFixture();
        var first = await fixture.ChecklistAsync();
        await fixture.ChecklistAsync();
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[1].ProcessoId = first.ProcessoId;
        await fixture.Db.SaveChangesAsync();
        var controller = new DashboardController(fixture.Db, NullLogger<DashboardController>.Instance);
        var response = Assert.IsType<JsonResult>(await controller.DadosCronoAnalise(null, null, null, null, null, null, null));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(response.Value));
        Assert.Equal(1, json.RootElement.GetProperty("total_processos").GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("total_checklists").GetInt32());
    }

    [Fact]
    public async Task ConclusaoNaoAceitaFimAntesDoInicioMesmoComDuracaoZero()
    {
        using var fixture = new DatabaseFixture();
        var check = await fixture.ChecklistAsync(completo: true);
        var crono = await fixture.Db.CronoAnalises.AsTracking().SingleAsync();
        crono.DataFim = crono.DataInicio!.Value.AddDays(-1); crono.Duracao = 0;
        await fixture.Db.SaveChangesAsync();
        var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"status":"concluido"}""")!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(fixture.Db).AtualizarChecklistAsync(check.Id, payload));
        Assert.Null(ExecutivoMetricas.Fase("Fase", new DateTime(1900, 1, 1), new DateTime(2026, 1, 1), 0).Dias);
    }

    [Fact]
    public async Task DashboardsAntigosTambemFiltramContratoExato()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(completo: true);
        await fixture.ChecklistAsync(completo: true);
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[0].Competencia = "INEA_069_22"; checks[1].Competencia = "INEA_069_22_TRANSP";
        var item = await fixture.Db.Itens.AsTracking().SingleAsync(i => i.ChecklistId == checks[1].Id);
        item.Analise = "nao_conforme";
        await fixture.Db.SaveChangesAsync();
        var controller = new DashboardController(fixture.Db, NullLogger<DashboardController>.Instance);
        var quality = Assert.IsType<JsonResult>(await controller.TaxaConformidade("INEA_069_22", null, null, null, null, null));
        using var qualityJson = JsonDocument.Parse(JsonSerializer.Serialize(quality.Value));
        Assert.Equal(100, qualityJson.RootElement.GetProperty("taxa").GetDouble());
        Assert.Equal(1, qualityJson.RootElement.GetProperty("total_avaliados").GetInt32());
        var crono = Assert.IsType<JsonResult>(await controller.DadosCronoAnalise("INEA_069_22", null, null, null, null, null, null));
        using var timeJson = JsonDocument.Parse(JsonSerializer.Serialize(crono.Value));
        Assert.Equal(1, timeJson.RootElement.GetProperty("total_checklists").GetInt32());
    }
}
