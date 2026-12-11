using Microsoft.EntityFrameworkCore;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ExecutivoMetricasTests
{
    private static ExecutivoRegistro Registro(int id, string area, int conformes, int nc, double? tempo = null) =>
        new(id, id, $"P-{id}", area, "Dispensa", "preliminar", "Concluído", nc > 0 ? "Com pendências" : "Sem não conformidades",
            true, nc > 0, conformes + nc, conformes, nc, 0, 0, new DateTime(2026, 12, 9), []) { TempoDias = tempo };

    [Fact]
    public void DatasPrevalecemSobreDuracaoAntigaEIntervaloInvertidoNaoEValido()
    {
        var inicio = new DateTime(2026, 12, 1);
        Assert.Equal(4, ExecutivoMetricas.Fase("Análise", inicio, inicio.AddDays(4), 999).Dias);
        Assert.Null(ExecutivoMetricas.Fase("Análise", inicio, inicio.AddDays(-1), 0).Dias);
        Assert.Null(ExecutivoMetricas.Fase("Análise", inicio, inicio.AddDays(3651), 10).Dias);
    }

    [Fact]
    public void DuracaoInformadaSemDatasEntraNaFaseMasNaoInventaJanelaDoChecklist()
    {
        var fase = ExecutivoMetricas.Fase(" Análise ", null, null, 12);
        Assert.Equal("Análise", fase.Nome);
        Assert.Equal(12, fase.Dias);
        Assert.Null(ExecutivoMetricas.JanelaDias([fase]));
        Assert.Null(ExecutivoMetricas.Fase("Análise", null, null, -1).Dias);
    }

    [Fact]
    public void JanelaNaoSomaFasesSobrepostasENaoIncluiDatasInvalidas()
    {
        var inicio = new DateTime(2026, 1, 1);
        var fases = new[] {
            ExecutivoMetricas.Fase("Preparação", inicio, inicio.AddDays(10), 0),
            ExecutivoMetricas.Fase("Análise", inicio.AddDays(5), inicio.AddDays(20), 0),
            ExecutivoMetricas.Fase("Importação inválida", new DateTime(1900, 1, 1), inicio, 30)
        };
        Assert.Equal(20, ExecutivoMetricas.JanelaDias(fases));
        Assert.Equal(25, fases.Sum(f => f.Dias));
    }

    [Fact]
    public void RankingMostraVolumeETaxaComBasesDiferentesESemAvaliacaoRetornaNulo()
    {
        var data = ExecutivoMetricas.Analisar([Registro(1, "A", 90, 10), Registro(2, "B", 0, 2), Registro(3, "C", 0, 0)]);
        Assert.Equal("A", data.Areas[0].Grupo);
        Assert.Equal(10, data.Areas.Single(a => a.Grupo == "A").TaxaNc);
        Assert.Equal(100, data.Areas.Single(a => a.Grupo == "B").TaxaNc);
        Assert.Null(data.Areas.Single(a => a.Grupo == "C").TaxaNc);
        Assert.Equal(2, data.ChecklistsComNc);
        Assert.Equal(11.76, data.TaxaNc);
        Assert.Equal(2, data.ComparacaoNc.Single().Checklists);
    }

    [Fact]
    public void PercentisUsamInterpolacaoEMedicoesZeroContinuamNaBase()
    {
        var rows = new[] { Registro(1, "A", 1, 0, 0), Registro(2, "A", 0, 1, 10), Registro(3, "A", 1, 0, 20), Registro(4, "B", 0, 1, null) };
        rows[0] = rows[0] with { Fases = [ExecutivoMetricas.Fase("Revisão", null, null, 0)] };
        rows[1] = rows[1] with { Fases = [ExecutivoMetricas.Fase("Revisão", null, null, 10)] };
        var data = ExecutivoMetricas.Analisar(rows);
        Assert.Equal(3, data.ChecklistsComTempo);
        Assert.Equal(1, data.SemJanelaValida);
        Assert.Equal(10, data.TempoMedioDias);
        Assert.Equal(10, data.MedianaDias);
        Assert.Equal(18, data.P90Dias);
        var fase = Assert.Single(data.Fases);
        Assert.Equal(2, fase.Medicoes);
        Assert.Equal(5, fase.MedianaDias);
        Assert.Equal(9, fase.P90Dias);
        Assert.Equal(1, fase.ChecklistsComNc);
        Assert.Equal(2, data.ChecklistsComDuracaoSemDatas);
    }

    [Fact]
    public void CategoriaContaItensMasChecklistUmaVezESemDataNaoInventaMes()
    {
        var a = Registro(1, "A", 2, 3) with { Categorias = [new("Documento", 3)], DataCriacao = null };
        var b = Registro(2, "A", 1, 1) with { Categorias = [new("Documento", 1)] };
        var data = ExecutivoMetricas.Analisar([a, b]);
        Assert.Equal(4, Assert.Single(data.Categorias).ItensNc);
        Assert.Equal(2, data.Categorias[0].Checklists);
        Assert.Equal(1, Assert.Single(data.Evolucao).Checklists);
        Assert.Null(data.TempoMedioDias);
        Assert.Null(data.P90Dias);
    }

    [Fact]
    public async Task ConsultaDeCronoUsaOMesmoRecorteDeChecklists()
    {
        using var fixture = new DatabaseFixture();
        var a = await fixture.ChecklistAsync(data: new DateTime(2026, 12, 9));
        await fixture.ChecklistAsync(data: new DateTime(2025, 12, 9));
        var crono = await fixture.Db.CronoAnalises.AsTracking().SingleAsync(c => c.ChecklistId == a.Id);
        crono.DataInicio = new DateTime(2026, 1, 1); crono.DataFim = new DateTime(2026, 1, 21); crono.Duracao = 999;
        await fixture.Db.SaveChangesAsync();
        var dados = await new ExecutivoService(fixture.Db).ObterAsync(null, null, new DateTime(2026, 12, 1), null);
        Assert.Equal(1, dados.Resumo.Checklists);
        Assert.Equal(20, Assert.Single(dados.Registros).TempoDias);
        Assert.Equal(20, dados.Analises.TempoMedioDias);
        Assert.Equal(1, Assert.Single(dados.Analises.Fases).Medicoes);
    }
}
