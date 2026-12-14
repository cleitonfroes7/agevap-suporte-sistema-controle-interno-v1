using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ChecklistApontamentosTests
{
    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);
    private static Dictionary<string, object?> Edicao(Item origem, object[] pontos, string status = "em_preenchimento", string analise = "nao_conforme") => new()
    {
        ["status"] = status,
        ["elementos"] = Json(new[] { new { id = origem.ElementoId, data_elemento = "2026-12-11", nup = "123",
            itens = new[] { new { id = origem.Id, analise, categoria = "Documento ausente", justificativa = "Primeiro",
                apontamentos = pontos } } } })
    };
    private static object Ponto(string texto, string categoria, int id = 0) => new { id, texto, categoria };

    private static async Task<Checklist> Criar(DatabaseFixture f, string status = "concluido", bool categoriaCompleta = true)
    {
        var processo = new Processo { Numero = "12345.123456/2026", Area = "AGEDOCE - Gerência Técnica" };
        f.Db.Processos.Add(processo);
        await f.Db.SaveChangesAsync();
        return await new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, new()
        {
            ["tipo"] = "gestor-unico", ["status"] = status, ["modalidade"] = "dispensa", ["entidade"] = "AGEDOCE",
            ["perguntas"] = Json(new[] { new { titulo = "Documento", date = "2026-12-11", nup = "123",
                subPerguntas = new[] { new { pergunta = "1.2 Outros apontamentos:", resposta = "nao_conforme",
                    categoria = "Documento ausente", justificativa = "Documento faltando",
                    apontamentos = new[] { Ponto("Documento faltando", "Documento ausente"),
                        Ponto("Assinatura faltando", categoriaCompleta ? "Assinatura ausente" : "") } } } } })
        });
    }

    [Fact]
    public async Task CadastroPersisteCategoriasIndependentesEIndicadoresContabilizamCadaApontamento()
    {
        using var f = new DatabaseFixture();
        var checklist = await Criar(f);
        f.Db.ChangeTracker.Clear();
        var itens = await f.Db.Itens.OrderBy(i => i.Id).ToListAsync();
        Assert.Equal(2, itens.Count);
        Assert.Null(itens[0].ApontamentoOrigemId);
        Assert.Equal(itens[0].Id, itens[1].ApontamentoOrigemId);
        Assert.Equal("Documento ausente", itens[0].Categoria);
        Assert.Equal("Assinatura ausente", itens[1].Categoria);
        Assert.Equal(checklist.Id, itens[1].ChecklistId);
        Assert.Equal(itens[0].ElementoId, itens[1].ElementoId);
        var dados = await new ExecutivoService(f.Db).ObterAsync(null, null, null, null);
        var registro = Assert.Single(dados.Registros);
        Assert.Equal(2, registro.NaoConformes);
        Assert.Equal(2, registro.Categorias.Count);
        Assert.All(registro.Categorias, categoria => Assert.Equal(1, categoria.Quantidade));
    }

    [Fact]
    public async Task EdicaoPreservaIdsNaoDuplicaERemoveSomenteOApontamentoEscolhido()
    {
        using var f = new DatabaseFixture();
        var checklist = await Criar(f);
        f.Db.ChangeTracker.Clear();
        var origem = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId == null);
        var filho = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId != null);
        var service = new ChecklistService(f.Db);
        var payload = Edicao(origem, [Ponto("Original", "Documento ausente", origem.Id), Ponto("Revisado", "Informação divergente", filho.Id)]);
        await service.AtualizarChecklistAsync(checklist.Id, payload);
        await service.AtualizarChecklistAsync(checklist.Id, payload);
        f.Db.ChangeTracker.Clear();
        Assert.Equal(2, await f.Db.Itens.CountAsync());
        Assert.Equal("Revisado", (await f.Db.Itens.SingleAsync(i => i.Id == filho.Id)).Justificativa);
        Assert.Equal("Informação divergente", (await f.Db.Itens.SingleAsync(i => i.Id == filho.Id)).Categoria);
        await service.AtualizarChecklistAsync(checklist.Id, Edicao(origem, [Ponto("Original", "Documento ausente", origem.Id)]));
        f.Db.ChangeTracker.Clear();
        Assert.Equal(origem.Id, (await f.Db.Itens.SingleAsync()).Id);
    }

    [Fact]
    public async Task ConclusaoExigeCategoriaDeTodosOsApontamentosMasRascunhoPermitePendencia()
    {
        using var f = new DatabaseFixture();
        var checklist = await Criar(f, "em_preenchimento", categoriaCompleta: false);
        f.Db.ChangeTracker.Clear();
        var origem = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId == null);
        var filho = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId != null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).AtualizarChecklistAsync(checklist.Id,
            Edicao(origem, [Ponto("Primeiro", "Documento ausente", origem.Id), Ponto("Segundo", "", filho.Id)], "concluido")));
        f.Db.ChangeTracker.Clear();
        Assert.Equal("em_preenchimento", (await f.Db.Checklists.SingleAsync()).Status);
        Assert.Null((await f.Db.Itens.SingleAsync(i => i.Id == filho.Id)).Categoria);
    }

    [Fact]
    public async Task CadastroConcluidoRejeitaCategoriaAusenteSemPersistirChecklist()
    {
        using var f = new DatabaseFixture();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Criar(f, categoriaCompleta: false));
        f.Db.ChangeTracker.Clear();
        Assert.Empty(await f.Db.Checklists.ToListAsync());
        Assert.Empty(await f.Db.Itens.ToListAsync());
    }

    [Fact]
    public async Task CategoriaLegadaETextoComMarcadoresSaoPreservadosSemDesmembramentoAutomatico()
    {
        using var f = new DatabaseFixture();
        var checklist = await f.ChecklistAsync();
        var item = await f.Db.Itens.AsTracking().SingleAsync();
        item.Pergunta = "9.4 Outros apontamentos:";
        item.Analise = "nao_conforme";
        item.Categoria = "Outro";
        item.Justificativa = "Texto antigo\n• Segunda observação";
        await f.Db.SaveChangesAsync();
        await new ChecklistService(f.Db).AtualizarChecklistAsync(checklist.Id, Edicao(item,
            [Ponto(item.Justificativa, "Outro", item.Id)]));
        f.Db.ChangeTracker.Clear();
        Assert.Equal("Texto antigo\n• Segunda observação", (await f.Db.Itens.SingleAsync()).Justificativa);
        Assert.Equal("Outro", (await f.Db.Itens.SingleAsync()).Categoria);
    }

    [Fact]
    public async Task NaoPermiteUsarIdDeOutroChecklist()
    {
        using var f = new DatabaseFixture();
        var checklist = await Criar(f);
        f.Db.ChangeTracker.Clear();
        var origem = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId == null);
        var outro = await f.ChecklistAsync();
        var idExterno = (await f.Db.Itens.SingleAsync(i => i.ChecklistId == outro.Id)).Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).AtualizarChecklistAsync(checklist.Id,
            Edicao(origem, [Ponto("Primeiro", "Documento ausente", origem.Id), Ponto("Invasão", "Outro", idExterno)])));
    }

    [Fact]
    public async Task AlterarParaConformeRemoveExtrasEExclusaoDoChecklistRespeitaVinculos()
    {
        using var f = new DatabaseFixture();
        var checklist = await Criar(f);
        f.Db.ChangeTracker.Clear();
        var origem = await f.Db.Itens.SingleAsync(i => i.ApontamentoOrigemId == null);
        var service = new ChecklistService(f.Db);
        await service.AtualizarChecklistAsync(checklist.Id, Edicao(origem, [], analise: "conforme"));
        f.Db.ChangeTracker.Clear();
        Assert.Single(await f.Db.Itens.ToListAsync());
        await service.AtualizarChecklistAsync(checklist.Id, Edicao(origem,
            [Ponto("Primeiro", "Documento ausente", origem.Id), Ponto("Novo", "Outro")]));
        f.Db.ChangeTracker.Clear();
        await service.DeletarChecklistAsync(checklist.Id);
        Assert.Empty(await f.Db.Itens.ToListAsync());
        Assert.Empty(await f.Db.Checklists.ToListAsync());
    }
}
