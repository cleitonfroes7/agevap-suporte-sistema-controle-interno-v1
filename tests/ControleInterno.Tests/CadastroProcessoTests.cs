using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using versaoCsharp.Controllers;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class CadastroProcessoTests
{
    private static Dictionary<string, string?> Dados(string numero = "12345.123456/2026") => new()
    {
        ["numero"] = numero, ["numero_siga"] = "SIGA livre - 42/26", ["objeto"] = "Teste",
        ["area"] = "AGEDOCE - Gerência Técnica", ["gestor"] = "Adriano Ferreira Batista"
    };

    [Fact]
    public async Task SigaPersistePodeSerLimpoEOmitirCampoPreservaValor()
    {
        using var f = new DatabaseFixture();
        var service = new ProcessoService(f.Db);
        var processo = await service.CriarProcessoAsync(Dados());
        f.Db.ChangeTracker.Clear();
        await service.AtualizarProcessoAsync(processo.Id, new() { ["objeto"] = "Outro objeto" });
        Assert.Equal("SIGA livre - 42/26", (await f.Db.Processos.SingleAsync()).NumeroSiga);
        await service.AtualizarProcessoAsync(processo.Id, new() { ["numero_siga"] = "" });
        f.Db.ChangeTracker.Clear();
        Assert.Null((await f.Db.Processos.SingleAsync()).NumeroSiga);
        Assert.Equal("12345.123456/2026", (await f.Db.Processos.SingleAsync()).Numero);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345.123456/26")]
    [InlineData("12345-123456/2026")]
    [InlineData("12345.123456/2026\nextra")]
    public async Task CadastroRejeitaSigadInvalido(string numero)
    {
        using var f = new DatabaseFixture();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ProcessoService(f.Db).CriarProcessoAsync(Dados(numero)));
        Assert.Empty(await f.Db.Processos.ToListAsync());
    }

    [Fact]
    public async Task BuscaPorSigaRetornaAmbosNumerosEListaDeGestoresUsaUsuariosAtivos()
    {
        using var f = new DatabaseFixture();
        var service = new ProcessoService(f.Db);
        await service.CriarProcessoAsync(Dados());
        await CadastroProcessoAtualizacao.AplicarAsync(f.Db);
        f.Db.Usuarios.AddRange(
            new Usuario { Name = "Gestor cadastrado como usuário", Login = "gestor", Email = "gestor@example.com", Empresa = "AGEVAP", Ativo = true },
            new Usuario { Name = "Usuário inativo", Login = "inativo", Email = "inativo@example.com", Ativo = false });
        await f.Db.SaveChangesAsync();
        var controller = new ProcessoController(service, f.Db, NullLogger<ProcessoController>.Instance)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var result = Assert.IsType<JsonResult>(await controller.ListarProcessosPaginados(busca: "SIGA livre"));
        var json = JsonSerializer.SerializeToElement(result.Value);
        var item = Assert.Single(json.GetProperty("itens").EnumerateArray());
        Assert.Equal("12345.123456/2026", item.GetProperty("numero_processo").GetString());
        Assert.Equal("SIGA livre - 42/26", item.GetProperty("numero_siga").GetString());
        result = Assert.IsType<JsonResult>(await controller.ListarFuncionarios());
        json = JsonSerializer.SerializeToElement(result.Value);
        var gestor = Assert.Single(json.GetProperty("funcionarios").EnumerateArray());
        Assert.Equal("Gestor cadastrado como usuário", gestor.GetProperty("nome").GetString());
        Assert.Equal("gestor@example.com", gestor.GetProperty("email").GetString());
        Assert.Equal("AGEVAP", gestor.GetProperty("area").GetString());
        Assert.DoesNotContain("Adriano Ferreira Batista", json.GetRawText());
        Assert.DoesNotContain("inativo@example.com", json.GetRawText());
    }

    [Fact]
    public async Task LegadoPreservaNumeroEVinculosMasAlteracaoExigeMascara()
    {
        using var f = new DatabaseFixture();
        var checklist = await f.ChecklistAsync();
        var original = (await f.Db.Processos.SingleAsync()).Numero;
        var service = new ProcessoService(f.Db);
        await service.AtualizarProcessoAsync(checklist.ProcessoId, new() { ["numero"] = original, ["numero_siga"] = "Livre" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AtualizarProcessoAsync(checklist.ProcessoId, new() { ["numero"] = "errado" }));
        Assert.Equal(checklist.ProcessoId, (await f.Db.Checklists.SingleAsync()).ProcessoId);
        Assert.Equal(original, (await f.Db.Processos.SingleAsync()).Numero);
    }

    [Fact]
    public async Task AtualizacaoEhIdempotenteEPreservaFuncionariosERespostas()
    {
        using var f = new DatabaseFixture();
        var checklist = await f.ChecklistAsync(completo: true);
        var registro = await f.Db.Checklists.AsTracking().SingleAsync();
        registro.Tipo = "ato-convocatorio-p1";
        var item = await f.Db.Itens.AsTracking().SingleAsync();
        item.Pergunta = CadastroProcessoAtualizacao.PerguntaAntiga;
        item.Justificativa = "Histórico preservado";
        f.Db.OrganogramaFuncionarios.Add(new() { Nome = "Adriano Ferreira Batista", Email = "adriano.batista@agedoce.org.br", Cargo = "Cargo mantido" });
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        await CadastroProcessoAtualizacao.AplicarAsync(f.Db);
        await CadastroProcessoAtualizacao.AplicarAsync(f.Db);
        f.Db.ChangeTracker.Clear();
        Assert.Equal(3, await f.Db.OrganogramaFuncionarios.CountAsync());
        Assert.Equal("Cargo mantido", (await f.Db.OrganogramaFuncionarios.SingleAsync(p => p.Email == "adriano.batista@agedoce.org.br")).Cargo);
        item = await f.Db.Itens.SingleAsync();
        Assert.Equal(CadastroProcessoAtualizacao.PerguntaCorreta, item.Pergunta);
        Assert.Equal("conforme", item.Analise);
        Assert.Equal("Histórico preservado", item.Justificativa);
    }

    [Theory]
    [InlineData("Técnica")]
    [InlineData("de Apoio aos CBHs")]
    [InlineData("Administrativa")]
    public void GerenciasECoordenacoesSaoAreasAgedoce(string nome)
    {
        foreach (var tipo in new[] { "Gerência", "Coordenação" })
        {
            var area = $"AGEDOCE - {tipo} {nome}";
            Assert.True(AreaOrganogramaCatalog.EhAreaOficial(area));
            Assert.Equal("AGEDOCE", OrganogramaVinculos.Resolver(area).Entidade);
        }
    }
}
