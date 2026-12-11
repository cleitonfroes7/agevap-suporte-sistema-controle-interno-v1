using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using versaoCsharp.Controllers;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class PersistenciaTests
{
    [Fact]
    public async Task EdicaoDoOrganogramaPersisteComNoTrackingGlobal()
    {
        using var fixture = new DatabaseFixture();
        var funcionario = new OrganogramaFuncionario { Nome = "Anterior", UnidadeId = "1", UnidadeNome = "Unidade" };
        fixture.Db.OrganogramaFuncionarios.Add(funcionario);
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();
        var controller = new OrganogramaController(fixture.Db, NullLogger<OrganogramaController>.Instance);
        await controller.Atualizar(funcionario.Id, new OrganogramaController.OrganogramaFuncionarioRequest
        { UnidadeId = "1", UnidadeNome = "Unidade", Nome = "Atualizado", Cargo = "Analista", Telefone = "123", Email = "teste@example.com", Local = "Sede" });
        Assert.Equal("Atualizado", (await fixture.Db.OrganogramaFuncionarios.AsNoTracking().SingleAsync()).Nome);
    }

    [Fact]
    public async Task LoginMigraHashLegadoNoBanco()
    {
        using var fixture = new DatabaseFixture();
        var legacy = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("senha-de-teste"))).ToLowerInvariant();
        fixture.Db.Usuarios.Add(new Usuario { Login = "teste", Email = "teste@example.com", Senha = legacy });
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();
        Assert.NotNull(await new AuthService(fixture.Db).AutenticarAsync("teste", "senha-de-teste"));
        var stored = await fixture.Db.Usuarios.AsNoTracking().SingleAsync();
        Assert.StartsWith("pbkdf2:", stored.Senha);
        Assert.NotNull(await new AuthService(fixture.Db).AutenticarAsync("teste", "senha-de-teste"));
    }

    [Fact]
    public async Task CategoriasNormalizadasSaoGravadasESegundaExecucaoNaoAltera()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync();
        var item = await fixture.Db.Itens.AsTracking().SingleAsync();
        item.Analise = "nao_conforme";
        item.Categoria = "  Categoria de teste  ";
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();
        var service = new ChecklistService(fixture.Db);
        Assert.Equal(1, await service.NormalizarCategoriasNaoConformidadeAsync());
        Assert.Equal("Categoria de teste", (await fixture.Db.Itens.AsNoTracking().SingleAsync()).Categoria);
        Assert.Equal(0, await service.NormalizarCategoriasNaoConformidadeAsync());
    }

    [Fact]
    public async Task EdicaoJsonConcluiChecklistEAtualizaCompetencia()
    {
        using var fixture = new DatabaseFixture();
        var checklist = await fixture.ChecklistAsync(completo: true);
        var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"status":"concluido","competencia":"Nova"}""")!;
        await new ChecklistService(fixture.Db).AtualizarChecklistAsync(checklist.Id, payload);
        var stored = await fixture.Db.Checklists.AsNoTracking().SingleAsync();
        Assert.Equal("concluido", stored.Status);
        Assert.Equal("Nova", stored.Competencia);
    }

    [Fact]
    public async Task EdicaoJsonNaoConcluiChecklistIncompleto()
    {
        using var fixture = new DatabaseFixture();
        var checklist = await fixture.ChecklistAsync();
        var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"status":"concluido"}""")!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(fixture.Db).AtualizarChecklistAsync(checklist.Id, payload));
        Assert.Equal("em_preenchimento", (await fixture.Db.Checklists.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task EdicaoJsonRejeitaTipoInvalido()
    {
        using var fixture = new DatabaseFixture();
        var checklist = await fixture.ChecklistAsync();
        var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"status":42}""")!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(fixture.Db).AtualizarChecklistAsync(checklist.Id, payload));
    }

    [Theory]
    [InlineData("gestor-unico", true)]
    [InlineData("ato-convocatorio-p1", false)]
    public async Task ExigenciaDeMarcosRespeitaModeloGestor(string tipo, bool podeConcluir)
    {
        using var fixture = new DatabaseFixture();
        var checklist = await fixture.ChecklistAsync(completo: true);
        var tracked = await fixture.Db.Checklists.AsTracking().SingleAsync();
        tracked.Tipo = tipo;
        fixture.Db.CronoAnalises.RemoveRange(await fixture.Db.CronoAnalises.ToListAsync());
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();
        var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"status":"concluido"}""")!;
        if (podeConcluir)
        {
            await new ChecklistService(fixture.Db).AtualizarChecklistAsync(checklist.Id, payload);
            Assert.Equal("concluido", (await fixture.Db.Checklists.AsNoTracking().SingleAsync()).Status);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(fixture.Db).AtualizarChecklistAsync(checklist.Id, payload));
        }
    }
}
