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
    private static Dictionary<string, object?> Payload(string entidade, bool concluir = false, string tipo = "ato-convocatorio-p2")
    {
        var modelo = ChecklistModelos.Obter(tipo, entidade);
        return new()
        {
            ["entidade"] = entidade, ["tipo"] = tipo, ["modalidade"] = "ato-convocatorio",
            ["status"] = concluir ? "concluido" : "em_preenchimento",
            ["perguntas"] = JsonSerializer.SerializeToElement(modelo["perguntas"]!.AsArray().Where(p => p?["item"] != null).Select(p => new
            {
                titulo = p!["elemento"]!.GetValue<string>(),
                date = concluir && !(entidade == "AGEDOCE" && int.Parse(p["item"]!.GetValue<string>()) is >= 36 and <= 45) ? "2026-12-14" : "",
                nup = entidade == "AGEDOCE" && int.Parse(p["item"]!.GetValue<string>()) is >= 36 and <= 45 ? "" : "NUP-" + p["item"]!.GetValue<string>(),
                subPerguntas = p["sub_perguntas"]!.AsArray().Select(s => new
                {
                    pergunta = s!["pergunta"]!.GetValue<string>(),
                    resposta = !concluir ? "" : entidade == "AGEDOCE" && int.Parse(p["item"]!.GetValue<string>()) is >= 36 and <= 45 ? "nao_se_aplica" : "conforme"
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
        Assert.Equal(doce, elementos.Any(p => p!["elemento"]!.GetValue<string>().Contains("ERRATAS")));
        Assert.Equal(doce ? Enumerable.Range(24, 36) : Enumerable.Range(24, 13), elementos.Select(p => int.Parse(p!["item"]!.GetValue<string>())));
        Assert.DoesNotContain(elementos, p => p!["item"]!.GetValue<string>().Contains('A'));
        if (doce)
        {
            Assert.Equal(7, modelo["perguntas"]!.AsArray().Count(p => p?["marco"] != null));
            foreach (var numero in Enumerable.Range(29, 26))
                Assert.Contains(elementos, p => p!["item"]!.GetValue<string>() == numero.ToString());
            Assert.DoesNotContain(elementos.SelectMany(p => p!["sub_perguntas"]!.AsArray()), p => p?["nup_por_item"] != null);
        }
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
        var item = await f.Db.Itens.SingleAsync(i => i.ChecklistId == checklist.Id && i.Pergunta.StartsWith("46.1 "));
        Assert.Null(item.Nup);
        Assert.Equal("NUP-46", (await f.Db.Elementos.SingleAsync(e => e.Id == item.ElementoId)).Nup);
        Assert.Equal("AGEDOCE", (await f.Db.Processos.SingleAsync()).Entidade);
        var original = await f.Db.Checklists.SingleAsync();
        Assert.Equal("AGEDOCE", original.Entidade);
        Assert.Contains(ChecklistModelos.VersaoAgedoceAto, original.ModeloVersao);
        var quantidade = await f.Db.Itens.CountAsync();
        var edicao = new Dictionary<string, object?>
        {
            ["entidade"] = "AGEVAP", ["modelo_versao"] = "outro",
            ["elementos"] = JsonSerializer.SerializeToElement(new[] { new { id = item.ElementoId, nup = "NUP-46-EDITADO", itens = new[] { new { id = item.Id, analise = "conforme" } } } })
        };
        await new ChecklistService(f.Db).AtualizarChecklistAsync(checklist.Id, edicao);
        f.Db.ChangeTracker.Clear();
        Assert.Equal("NUP-46-EDITADO", (await f.Db.Elementos.SingleAsync(e => e.Id == item.ElementoId)).Nup);
        Assert.Null((await f.Db.Itens.SingleAsync(i => i.Id == item.Id)).Nup);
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
    public async Task DocumentosDaAgedoceSalvamNupProprioERetornamNaOrdemAoReabrir()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        var service = new ChecklistService(f.Db);
        var checklist = await service.CriarChecklistAsync(processo.Id, Payload("AGEDOCE", concluir: true));
        f.Db.ChangeTracker.Clear();
        var salvo = await service.BuscarPorIdAsync(checklist.Id);
        var elementos = salvo.Elementos.OrderBy(e => e.Id).ToArray();
        Assert.Equal(Enumerable.Range(24, 36), elementos.Select(e => int.Parse(e.ElementoNome.Split('-')[0].Trim())));
        foreach (var numero in Enumerable.Range(46, 9))
        {
            var documento = Assert.Single(elementos, e => e.ElementoNome.StartsWith(numero + "-"));
            Assert.Equal("NUP-" + numero, documento.Nup);
            Assert.All(salvo.Itens.Where(i => i.ElementoId == documento.Id), i => Assert.Null(i.Nup));
        }
        Assert.Equal(7, salvo.CronoAnalises.Count);
        Assert.Contains(salvo.CronoAnalises, c => c.Fase == "Edital do Ato Convocatório - item 27");
        Assert.Contains(salvo.CronoAnalises, c => c.Fase.EndsWith("46, 47, 48, 49, 50, 51, 52, 53, 54 e 55"));
        var parte3 = await service.CriarChecklistAsync(processo.Id, Payload("AGEDOCE", tipo: "ato-convocatorio-p3"));
        f.Db.ChangeTracker.Clear();
        var continuacao = await service.BuscarPorIdAsync(parte3.Id);
        Assert.Equal(Enumerable.Range(60, 29), continuacao.Elementos.OrderBy(e => e.Id).Select(e => int.Parse(e.ElementoNome.Split('-')[0].Trim())));
    }

    [Fact]
    public void Parte3ContinuaNumeracaoDaParte2SomenteParaAgedoce()
    {
        var doce = ChecklistModelos.Obter("ato-convocatorio-p3", "AGEDOCE")["perguntas"]!.AsArray();
        var comum = ChecklistModelos.Obter("ato-convocatorio-p3", "AGEVAP")["perguntas"]!.AsArray();
        Assert.Equal("60", doce.First(p => p?["item"] != null)!["item"]!.GetValue<string>());
        Assert.Equal("37", comum.First(p => p?["item"] != null)!["item"]!.GetValue<string>());
        Assert.All(doce.Where(p => p?["marco"] != null), p => Assert.Matches(@"\bitem(?:s)?\s+\d|\bitens\s+\d", p!["marco"]!.GetValue<string>()));
    }

    [Fact]
    public async Task NovoFluxoRecusaNupNosSubitensSemGravarChecklist()
    {
        using var f = new DatabaseFixture();
        var processo = await Processo(f);
        var dados = Payload("AGEDOCE");
        var perguntas = JsonNode.Parse(((JsonElement)dados["perguntas"]!).GetRawText())!.AsArray();
        perguntas.Single(p => p!["titulo"]!.GetValue<string>().StartsWith("46-"))!["subPerguntas"]![0]!["nup"] = "NUP-ERRADO";
        dados["perguntas"] = JsonSerializer.SerializeToElement(perguntas);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ChecklistService(f.Db).CriarChecklistAsync(processo.Id, dados));
        Assert.Empty(await f.Db.Checklists.ToListAsync());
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
    public void PdfResumeDocumentoConformeSemPerguntasENupsDeSubitens()
    {
        var request = new ChecklistPdfService.ChecklistPdfRequest(1, "Teste", "ato", "Área", "Gestor", "ANA", "14/12/2026", "CI", false, null, null,
            [new(1, "32- DOCUMENTAÇÃO", "14/12/2026", "")],
            [new(1, "32.1 Protocolo <teste>", "conforme", null, null, "100; 200<script>")], "AGEDOCE");
        var renderer = typeof(ChecklistPdfService).GetMethod("GerarHtml", BindingFlags.Static | BindingFlags.NonPublic)!;
        var html = Assert.IsType<string>(renderer.Invoke(null, [request]));
        Assert.Contains("32- DOCUMENTAÇÃO", System.Net.WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("32.1 Protocolo", html);
        Assert.DoesNotContain("100; 200", html);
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
