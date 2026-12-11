using Microsoft.EntityFrameworkCore;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ExecutivoTests
{
    [Fact]
    public async Task ContagensNaoDuplicamProcessosENaoIncluemNaoSeAplicaNaConformidade()
    {
        using var fixture = new DatabaseFixture();
        var primeiro = await fixture.ChecklistAsync(completo: true);
        var segundo = await fixture.ChecklistAsync();
        var checks = await fixture.Db.Checklists.AsTracking().OrderBy(c => c.Id).ToListAsync();
        checks[0].Status = "concluido";
        checks[1].ProcessoId = primeiro.ProcessoId;
        var item = await fixture.Db.Itens.AsTracking().SingleAsync(i => i.ChecklistId == segundo.Id);
        item.Analise = "nao_conforme"; item.Categoria = "Documento ausente";
        fixture.Db.Itens.Add(new Item { ChecklistId = segundo.Id, ElementoId = item.ElementoId, Pergunta = "Não aplicável", Analise = "nao_se_aplica" });
        await fixture.Db.SaveChangesAsync();
        var data = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        Assert.Equal(1, data.Resumo.Processos);
        Assert.Equal(2, data.Resumo.Checklists);
        Assert.Equal(2, data.Resumo.ItensAvaliados);
        Assert.Equal(1, data.Resumo.Concluidos);
        Assert.Equal(1, data.Resumo.ComPendencias);
        Assert.Equal(50, data.Resumo.TaxaConformidade);
        Assert.Equal("Em preenchimento", data.Registros.Single(r => r.Id == segundo.Id).Resultado);
    }

    [Fact]
    public async Task CategoriasContamItensESemCategoriaPermaneceExplicito()
    {
        using var fixture = new DatabaseFixture();
        var check = await fixture.ChecklistAsync();
        var item = await fixture.Db.Itens.AsTracking().SingleAsync();
        item.Analise = "nao_conforme"; item.Categoria = "Documento ausente";
        fixture.Db.Itens.AddRange(
            new Item { ChecklistId = check.Id, ElementoId = item.ElementoId, Pergunta = "Outro documento", Analise = "nao_conforme", Categoria = " Documento ausente " },
            new Item { ChecklistId = check.Id, ElementoId = item.ElementoId, Pergunta = "Sem categoria", Analise = "nao_conforme" });
        await fixture.Db.SaveChangesAsync();
        var data = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        var registro = Assert.Single(data.Registros);
        Assert.Equal(2, registro.Categorias.Single(c => c.Categoria == "Documento ausente").Quantidade);
        Assert.Equal(1, registro.Categorias.Single(c => c.Categoria == "Sem categoria").Quantidade);
        Assert.Equal(3, registro.Categorias.Sum(c => c.Quantidade));
        Assert.Equal(registro.NaoConformes, registro.Categorias.Sum(c => c.Quantidade));
    }

    [Theory]
    [InlineData(false, "Com pendências")]
    [InlineData(true, "Ajustes confirmados")]
    public async Task ResultadoUsaConfirmacaoRegistrada(bool confirmado, string resultado)
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        var check = await fixture.Db.Checklists.AsTracking().SingleAsync();
        check.Status = "concluido"; check.AjustesConfirmados = confirmado;
        var item = await fixture.Db.Itens.AsTracking().SingleAsync();
        item.Analise = "nao_conforme";
        await fixture.Db.SaveChangesAsync();
        var data = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        Assert.Equal(resultado, Assert.Single(data.Registros).Resultado);
        Assert.Equal(confirmado, Assert.Single(data.Registros).AjustesConfirmados);
        Assert.Equal(1, data.Resumo.NaoConformidades);
        Assert.Equal(confirmado ? 0 : 1, data.Resumo.ComPendencias);
    }

    [Fact]
    public async Task AusenciaDeAreaEDeAvaliacaoNaoEInferida()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        var data = await new ExecutivoService(fixture.Db).ObterAsync("__SEM_AREA__", null, null, null);
        Assert.Equal(1, data.Resumo.SemArea);
        Assert.Null(data.Resumo.TaxaConformidade);
        Assert.Equal("Área não informada", Assert.Single(data.Registros).Area);
        Assert.Equal(1, data.Registros[0].SemResposta);
    }

    [Fact]
    public async Task PeriodoEModalidadeUsamOMesmoRecorteNosTresDiagramas()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 3), modalidade: "pedido-cotacao");
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 9, 23, 59, 59), modalidade: "pedido-cotacao");
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 10), modalidade: "pedido-cotacao");
        await fixture.ChecklistAsync(data: new DateTime(2026, 12, 9), modalidade: "dispensa");
        var service = new ExecutivoService(fixture.Db);
        var data = await service.ObterAsync(null, "Pedido de Cotação", new DateTime(2026, 12, 3), new DateTime(2026, 12, 9));
        Assert.Equal(2, data.Resumo.Checklists);
        Assert.All(data.Registros, row => Assert.Equal("Pedido de Cotação", row.Modalidade));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ObterAsync(null, null, new DateTime(2026, 12, 10), new DateTime(2026, 12, 9)));
    }

    [Fact]
    public async Task FiltroDeAreaNaoTrazRegistrosDeOutraArea()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        await fixture.ChecklistAsync();
        var processos = await fixture.Db.Processos.AsTracking().OrderBy(p => p.Id).ToListAsync();
        processos[0].Area = AreaOrganogramaCatalog.AreasOficiais[0];
        processos[1].Area = AreaOrganogramaCatalog.AreasOficiais[1];
        await fixture.Db.SaveChangesAsync();
        var data = await new ExecutivoService(fixture.Db).ObterAsync(AreaOrganogramaCatalog.AreasOficiais[0], null, null, null);
        Assert.Equal(1, data.Resumo.Checklists);
        Assert.Equal(AreaOrganogramaCatalog.AreasOficiais[0], Assert.Single(data.Registros).Area);
    }

    [Fact]
    public async Task SemResultadosRetornaTaxaAusenteEContagensZero()
    {
        using var fixture = new DatabaseFixture();
        var data = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        Assert.Empty(data.Registros);
        Assert.Equal(0, data.Resumo.Processos);
        Assert.Equal(0, data.Resumo.Checklists);
        Assert.Null(data.Resumo.TaxaConformidade);
    }
}
