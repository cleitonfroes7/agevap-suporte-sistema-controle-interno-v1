using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using versaoCsharp.Controllers;
using versaoCsharp.Models;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class ChecklistEntidadeTests
{
    private static Dictionary<string, object?> Payload(string entidade, bool concluir = false)
    {
        var modelo = ChecklistModelos.Obter("ato-convocatorio-p2", entidade);
        return new()
        {
            ["entidade"] = entidade, ["tipo"] = "ato-convocatorio-p2", ["modalidade"] = "ato-convocatorio",
            ["status"] = concluir ? "concluido" : "em_preenchimento",
            ["perguntas"] = JsonSerializer.SerializeToElement(modelo["perguntas"]!.AsArray().Where(p => p?["item"] != null).Select(p => new
            {
                titulo = p!["elemento"]!.GetValue<string>(), date = concluir ? "2026-12-14" : "",
                nup = concluir && p["item"]!.GetValue<string>() != "32" ? "NUP-GERAL" : "",
                subPerguntas = p["sub_perguntas"]!.AsArray().Select(s => new
                {
                    pergunta = s!["pergunta"]!.GetValue<string>(),
                    resposta = !concluir ? "" : s!["pergunta"]!.GetValue<string>().StartsWith("31A.")
                        || s["pergunta"]!.GetValue<string>().StartsWith("31B.") ? "nao_se_aplica" : "conforme",
                    nup = s["nup_por_item"]?.GetValue<bool>() == true ? "NUP-100; NUP-200" : ""
                }).ToArray()
            }).ToArray()),
            ["marcos"] = JsonSerializer.SerializeToElement(modelo["perguntas"]!.AsArray().Where(p => p?["marco"] != null).Select(p => new
            {
                nome = p!["marco"]!.GetValue<string>(), data_inicio = "2026-12-14", data_fim = "2026-12-14", tempo_dias = 0
            }).ToArray())
        };
    }

    private static async Task<Processo> Processo(DatabaseFixture f, string? entidade = null)
    {
        var processo = new Processo { Numero = "12345.123456/2026", Entidade = entidade, Area = "Gerência Administrativa" };
        f.Db.Processos.Add(processo);
        await f.Db.SaveChangesAsync();
        return processo;
    }

    [Theory]
    [InlineData("AGEVAP", false)]
    [InlineData("AGEGRANDE", false)]
    [InlineData("AGEDOCE", true)]
    public void ModeloMantemBaseEIncluiExcecoesSomenteNoDoce(string entidade, bool doce)
    {
        var modelo = ChecklistModelos.Obter("ato-convocatorio-p2", entidade);
        var elementos = modelo["perguntas"]!.AsArray().Where(p => p?["item"] != null).ToArray();
        Assert.Equal(doce, elementos.Any(p => p!["item"]!.GetValue<string>() == "31A"));
        Assert.Equal(doce, elementos.Any(p => p!["item"]!.GetValue<string>() == "31B"));
        var documento = elementos.Single(p => p!["item"]!.GetValue<string>() == "32")!;
        Assert.Equal(doce ? 12 : 3, documento["sub_perguntas"]!.AsArray().Count);
        foreach (var e in elementos)
        {
            var perguntas = e!["sub_perguntas"]!.AsArray().Select(p => p!["pergunta"]!.GetValue<string>()).ToArray();
            var outros = Array.FindIndex(perguntas, p => p.Contains("Outros apontamentos"));
            if (outros >= 0) Assert.Equal(perguntas.Length - 1, outros);
            Assert.All(perguntas, pergunta => Assert.InRange(pergunta.Length, 1, 200));
            Assert.Equal(perguntas.Length, perguntas.Distinct().Count());
        }
        Assert.Contains("24.1 Com as devidas recomendações", modelo.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    [Fact]
    public async Task CadastroCongelaEntidadeEModeloEPreservaNupsAoReabrir()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        var checklist = await new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, Payload("AGEDOCE"));
        f.Db.ChangeTracker.Clear();
        var item = await f.Db.Itens.SingleAsync(i => i.ChecklistId == checklist.Id && i.Pergunta.StartsWith("32.1 "));
        Assert.Equal("NUP-100; NUP-200", item.Nup);
        Assert.Equal("AGEDOCE", (await f.Db.Processos.SingleAsync()).Entidade);
        var original = await f.Db.Checklists.SingleAsync();
        Assert.Equal("AGEDOCE", original.Entidade);
        Assert.Contains(ChecklistModelos.Versao, original.ModeloVersao);
        var quantidade = await f.Db.Itens.CountAsync();
        var edicao = new Dictionary<string, object?>
        {
            ["entidade"] = "AGEVAP", ["modelo_versao"] = "outro",
            ["elementos"] = JsonSerializer.SerializeToElement(new[] { new { id = item.ElementoId, itens = new[] { new { id = item.Id, nup = "NUP-300; NUP-400" } } } })
        };
        await new ChecklistService(f.Db).AtualizarChecklistAsync(checklist.Id, edicao);
        f.Db.ChangeTracker.Clear();
        Assert.Equal("NUP-300; NUP-400", (await f.Db.Itens.SingleAsync(i => i.Id == item.Id)).Nup);
        Assert.Equal("AGEDOCE", (await f.Db.Checklists.SingleAsync()).Entidade);
        Assert.Equal(original.ModeloVersao, (await f.Db.Checklists.SingleAsync()).ModeloVersao);
        Assert.Equal(quantidade, await f.Db.Itens.CountAsync());
    }

    [Fact]
    public async Task CadastroRecusaPerguntasDeOutraEntidadeEItensOmitidos()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        var dados = Payload("AGEDOCE");
        dados["entidade"] = "AGEVAP";
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, dados));
        dados = Payload("AGEDOCE");
        var perguntas = JsonNode.Parse(((JsonElement)dados["perguntas"]!).GetRawText())!.AsArray();
        perguntas[0]!["subPerguntas"]!.AsArray().Clear();
        dados["perguntas"] = JsonSerializer.SerializeToElement(perguntas);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, dados));
        Assert.Empty(await f.Db.Checklists.ToListAsync());
        Assert.Null((await f.Db.Processos.SingleAsync()).Entidade);
    }

    [Fact]
    public async Task ProcessoComEntidadeDefinidaRecusaOutraEUsuarioNaoDefineModelo()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f, "AGEDOCE");
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, Payload("AGEVAP")));
        var dados = Payload("AGEDOCE");
        dados.Remove("entidade");
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, dados));
    }

    [Fact]
    public async Task ExcecoesSemOcorrenciaAceitamNaoSeAplica()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        var checklist = await new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, Payload("AGEDOCE", concluir: true));
        Assert.Equal("concluido", checklist.Status);
    }

    [Fact]
    public async Task ChecklistLegadoNaoRecebePerguntasNovasQuandoProcessoGanhaEntidade()
    {
        using var f = new DatabaseFixture();
        var legado = await f.ChecklistAsync(completo: true);
        var registro = await f.Db.Checklists.AsTracking().SingleAsync();
        registro.Tipo = "ato-convocatorio-p2";
        var processo = await f.Db.Processos.AsTracking().SingleAsync();
        processo.Entidade = "AGEDOCE";
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        await new ChecklistService(f.Db).AtualizarChecklistAsync(legado.Id, new() { ["status"] = "em_preenchimento" });
        Assert.Null((await f.Db.Checklists.SingleAsync()).Entidade);
        Assert.Null((await f.Db.Checklists.SingleAsync()).ModeloVersao);
        Assert.Single(await f.Db.Itens.ToListAsync());
    }

    [Fact]
    public async Task DashboardUsaEntidadeGravadaMesmoComAreaCentralEOuOutraEntidadeNoProcesso()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        await new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, Payload("AGEDOCE"));
        processo.Entidade = "AGEVAP";
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        var dados = await new ExecutivoService(f.Db).ObterAsync(null, null, null, null);
        Assert.Equal("AGEDOCE", Assert.Single(dados.Registros).Entidade);
    }

    [Fact]
    public void PdfMostraPerguntaENupsMesmoQuandoConformeEEscapaConteudo()
    {
        var request = new ChecklistPdfService.ChecklistPdfRequest(1, "Teste", "ato", "Área", "Gestor", "ANA", "14/12/2026", "CI", false, null, null,
            [new(1, "32- DOCUMENTAÇÃO", "14/12/2026", "")],
            [new(1, "32.1 Protocolo <teste>", "conforme", null, null, "100; 200<script>")], true);
        var renderer = typeof(ChecklistPdfService).GetMethod("GerarHtml", BindingFlags.Static | BindingFlags.NonPublic)!;
        var html = Assert.IsType<string>(renderer.Invoke(null, [request]));
        Assert.Contains("32.1 Protocolo &lt;teste&gt;", html);
        Assert.Contains("100; 200&lt;script&gt;", html);
        Assert.DoesNotContain("200<script>", html);
    }

    [Fact]
    public async Task CadastroEEdicaoDoProcessoPelasRotasDaTelaPreservamEntidade()
    {
        using var f = new DatabaseFixture();
        var controller = new ProcessoController(new ProcessoService(f.Db), f.Db, NullLogger<ProcessoController>.Instance)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var result = Assert.IsType<JsonResult>(await controller.SalvarProcesso(new CriarProcessoRequest
        {
            Numero = "12345.123456/2026", Entidade = "AGEDOCE", Objeto = "Teste", Modalidade = "ato-convocatorio",
            Area = "Gerência Administrativa", DataAbertura = "2026-12-14", Competencia = "ANA"
        }));
        Assert.True(JsonSerializer.SerializeToElement(result.Value).GetProperty("success").GetBoolean());
        var processo = await f.Db.Processos.SingleAsync();
        var detalhes = Assert.IsType<JsonResult>(await controller.DetalhesProcesso(processo.Id));
        Assert.Equal("AGEDOCE", JsonSerializer.SerializeToElement(detalhes.Value).GetProperty("processo").GetProperty("entidade").GetString());
        await controller.EditarProcesso(processo.Id, new AtualizarProcessoRequest { Entidade = "AGEGRANDE" });
        f.Db.ChangeTracker.Clear();
        Assert.Equal("AGEGRANDE", (await f.Db.Processos.SingleAsync()).Entidade);
    }
}
