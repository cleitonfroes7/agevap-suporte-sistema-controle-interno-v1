using Microsoft.EntityFrameworkCore;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class RelatorioTests
{
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public async Task ResumoUsaDadosReaisSemDuplicarProcessosENaoIncluiNaoSeAplicaNaTaxa()
    {
        using var fixture = new DatabaseFixture();
        var primeiro = await fixture.ChecklistAsync(completo: true);
        var segundo = await fixture.ChecklistAsync();
        var checklists = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checklists[0].Status = "concluido";
        checklists[1].ProcessoId = primeiro.ProcessoId;
        var item = await fixture.Db.Itens.AsTracking().SingleAsync(i => i.ChecklistId == segundo.Id);
        item.Analise = "nao_conforme";
        fixture.Db.Itens.Add(new Item { ChecklistId = segundo.Id, ElementoId = item.ElementoId, Pergunta = "Não aplicável", Analise = "nao_se_aplica" });
        await fixture.Db.SaveChangesAsync();
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, "todos");
        Assert.Equal(1, result.Resumo.Processos);
        Assert.Equal(2, result.Resumo.Checklists);
        Assert.Equal(1, result.Resumo.Concluidos);
        Assert.Equal(2, result.Resumo.ItensAvaliados);
        Assert.Equal(50, result.Resumo.TaxaConformidade);
        Assert.Equal(50, Assert.Single(result.Modalidades).TaxaNaoConformidade);
    }

    [Fact]
    public async Task PeriodoIncluiPrimeiroEUltimoDiaEExcluiDatasForaDoIntervalo()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 3));
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 9, 23, 59, 59));
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 2, 23, 59, 59));
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 10));
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(7, null);
        Assert.Equal(2, result.Resumo.Checklists);
        Assert.Equal(new DateTime(2026, 12, 3), result.Inicio);
        Assert.Equal(new DateTime(2026, 12, 9), result.Fim);
    }

    [Fact]
    public async Task FiltroUnificaAliasesDeModalidade()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(modalidade: "pedido-cotacao");
        await fixture.ChecklistAsync(modalidade: "Pedido de Cotação");
        await fixture.ChecklistAsync(modalidade: "dispensa");
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, "pedido de cotacao");
        Assert.Equal(2, result.Resumo.Checklists);
        Assert.Equal("Pedido de Cotação", Assert.Single(result.Modalidades).Modalidade);
    }

    [Fact]
    public async Task DuracoesInvalidasEConfirmacoesSemDatasValidasSaoExcluidas()
    {
        using var fixture = new DatabaseFixture();
        var primeiro = await fixture.ChecklistAsync(data: new DateTime(2026, 12, 3));
        var segundo = await fixture.ChecklistAsync(data: new DateTime(2026, 12, 3));
        var cronos = await fixture.Db.CronoAnalises.AsTracking().OrderBy(c => c.Id).ToListAsync();
        cronos[0].DataInicio = new DateTime(2026, 12, 1);
        cronos[0].DataFim = new DateTime(2026, 12, 6);
        cronos[0].Duracao = 999;
        cronos[1].DataFim = cronos[1].DataInicio!.Value.AddDays(-1);
        var checklists = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checklists[0].AjustesConfirmados = true;
        checklists[0].AjustesConfirmadosEm = new DateTime(2026, 12, 8);
        checklists[1].AjustesConfirmados = true;
        checklists[1].AjustesConfirmadosEm = new DateTime(2026, 12, 2);
        foreach (var item in await fixture.Db.Itens.AsTracking().ToListAsync()) item.Analise = "nao_conforme";
        await fixture.Db.SaveChangesAsync();
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, null);
        Assert.Equal(5, Assert.Single(result.Fases).MediaDias);
        Assert.Equal(1, Assert.Single(result.Fases).Registros);
        Assert.Equal(5, Assert.Single(result.Confirmacoes).MediaDias);
        Assert.Equal(1, Assert.Single(result.Confirmacoes).Confirmacoes);
    }

    [Fact]
    public async Task PeriodoSemDadosRetornaZeroEListasVazias()
    {
        using var fixture = new DatabaseFixture();
        var service = new RelatorioService(fixture.Db, new FixedClock());
        var result = await service.GerarAsync(30, null);
        Assert.Equal(0, result.Resumo.Checklists);
        Assert.Equal(0, result.Resumo.TaxaConformidade);
        Assert.Empty(result.Fases);
        Assert.Empty(result.Modalidades);
        Assert.Empty(result.Confirmacoes);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GerarAsync(0, null));
    }

    [Fact]
    public async Task RelatorioConciliaComOExecutivoEUsaAMesmaValidacaoDeTempo()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(completo: true);
        await fixture.ChecklistAsync();
        var cronos = await fixture.Db.CronoAnalises.AsTracking().OrderBy(c => c.Id).ToListAsync();
        cronos[0].DataInicio = new DateTime(1990, 1, 1);
        cronos[0].DataFim = new DateTime(1990, 1, 5);
        cronos[0].Duracao = 4;
        cronos[1].DataFim = cronos[1].DataInicio;
        await fixture.Db.SaveChangesAsync();
        var relatorio = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, null);
        var executivo = await new ExecutivoService(fixture.Db).ObterAsync(null, null, new DateTime(2026, 11, 10), new DateTime(2026, 12, 9));
        Assert.Equal(executivo.Resumo, relatorio.Executivo.Resumo);
        Assert.Equal(1, relatorio.Executivo.Analises.ChecklistsComTempo);
        Assert.Equal(0, Assert.Single(relatorio.Fases).MediaDias);
        Assert.Equal(1, relatorio.Executivo.Analises.FasesSemDuracao);
    }

    [Fact]
    public async Task HistoricoCompletoIncluiRegistrosSemDataSemInventarTempo()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(data: new DateTime(2020, 1, 1));
        var segundo = await fixture.ChecklistAsync();
        var checklist = await fixture.Db.Checklists.AsTracking().SingleAsync(c => c.Id == segundo.Id);
        checklist.DataCriacao = null;
        await fixture.Db.SaveChangesAsync();
        var service = new RelatorioService(fixture.Db, new FixedClock());
        Assert.Equal(0, (await service.GerarAsync(30, null)).Resumo.Checklists);
        var historico = await service.GerarAsync(30, null, todoPeriodo: true);
        Assert.True(historico.TodoPeriodo);
        Assert.Equal(2, historico.Resumo.Checklists);
        Assert.Equal(1, historico.Executivo.Resumo.SemData);
        Assert.Equal(new DateTime(2020, 1, 1), historico.Inicio);
    }

    [Fact]
    public async Task AcompanhamentoAgrupaProcessoPreservaNcEUsaJanelaSemSomarFases()
    {
        using var fixture = new DatabaseFixture();
        var primeiro = await fixture.ChecklistAsync();
        await fixture.ChecklistAsync();
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[0].AjustesConfirmados = true;
        checks[1].ProcessoId = primeiro.ProcessoId;
        foreach (var item in await fixture.Db.Itens.AsTracking().ToListAsync()) item.Analise = "nao_conforme";
        var cronos = await fixture.Db.CronoAnalises.AsTracking().OrderBy(c => c.Id).ToListAsync();
        cronos[0].DataInicio = new DateTime(2026, 12, 1); cronos[0].DataFim = new DateTime(2026, 12, 5);
        cronos[1].DataInicio = new DateTime(2026, 12, 3); cronos[1].DataFim = new DateTime(2026, 12, 9);
        await fixture.Db.SaveChangesAsync();
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, null);
        var processo = Assert.Single(result.Processos);
        Assert.Equal(2, processo.Checklists);
        Assert.Equal(2, processo.ItensNc);
        Assert.Equal(1, processo.Pendencias);
        Assert.Equal(8, processo.JanelaDias);
        Assert.Equal("NC sem confirmação de ajustes", processo.Situacao);
    }

    [Fact]
    public async Task FiltroDeAreaEContratoExatoNaoDuplicaContratacoes()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        await fixture.ChecklistAsync();
        var checks = await fixture.Db.Checklists.AsTracking().Include(c => c.Processo).OrderBy(c => c.Id).ToListAsync();
        checks[0].Competencia = "INEA_069_22, ANA_036_25"; checks[0].Processo!.Area = "DIPLAE";
        checks[1].Competencia = "INEA_069_22_TRANSP"; checks[1].Processo!.Area = "Gerência Financeira";
        await fixture.Db.SaveChangesAsync();
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, null,
            area: "DIPLAE", contrato: "INEA 069/22");
        Assert.Equal(1, result.Resumo.Processos);
        Assert.Equal(1, result.Resumo.Checklists);
        Assert.Equal(2, result.Executivo.Analises.Contratos.Count);
        Assert.Equal("Diretoria de Planejamento e Ações Estratégicas", result.AreaFiltro);
    }

    [Fact]
    public async Task ConfirmacaoSemNcNaoCriaUmaCorrecaoNoRelatorio()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(completo: true);
        var check = await fixture.Db.Checklists.AsTracking().SingleAsync();
        check.AjustesConfirmados = true; check.AjustesConfirmadosEm = new DateTime(2026, 12, 9);
        await fixture.Db.SaveChangesAsync();
        var result = await new RelatorioService(fixture.Db, new FixedClock()).GerarAsync(30, null);
        Assert.Empty(result.Confirmacoes);
        Assert.Equal(0, result.Resumo.NaoConformes);
    }

    private sealed class MidnightClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 10, 1, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task CorteDoPeriodoUsaHorarioDeBrasilia()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        var result = await new RelatorioService(fixture.Db, new MidnightClock()).GerarAsync(1, null);
        Assert.Equal(new DateTime(2026, 12, 9), result.Fim);
        Assert.Equal(22, result.GeradoEm.Hour);
        Assert.Equal(1, result.Resumo.Checklists);
    }
}
