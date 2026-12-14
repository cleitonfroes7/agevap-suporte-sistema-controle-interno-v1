using System.Text.Json;
using System.Text.Json.Nodes;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public static class ChecklistModelos
{
    public const string Versao = "2026-12-14-entidades-1";
    private static readonly Dictionary<string, string> Arquivos = new()
    {
        ["gestor-unico"] = "perguntas_gestor.json",
        ["ato-convocatorio-p1"] = "perguntas_ato1.json",
        ["ato-convocatorio-p2"] = "perguntas_ato2.json",
        ["ato-convocatorio-p3"] = "perguntas_ato3.json",
        ["pedido-cot-dispensa-p1"] = "perguntas_pedido_dispensa1.json",
        ["pedido-cot-dispensa-p2"] = "perguntas_pedido_dispensa2.json",
        ["pedido-cot-dispensa-p3"] = "perguntas_pedido_dispensa3.json",
        ["agegoias-consulta-p1"] = "perguntas_agegoias_consulta1.json",
        ["agegoias-consulta-p2"] = "perguntas_agegoias_consulta2.json",
        ["agegoias-selecao-p1"] = "perguntas_agegoias_selecao1.json",
        ["agegoias-selecao-p2"] = "perguntas_agegoias_selecao2.json",
        ["agegoias-selecao-p3"] = "perguntas_agegoias_selecao3.json"
    };

    public static string EntidadeValida(string? valor)
    {
        var entidade = (valor ?? "").Trim().ToUpperInvariant().Replace("Á", "A");
        return EmpresasAcesso.Todas.Contains(entidade) ? entidade
            : throw new InvalidOperationException("Selecione a entidade do processo.");
    }

    public static JsonObject Obter(string tipo, string entidade)
    {
        entidade = EntidadeValida(entidade);
        if (!Arquivos.TryGetValue(tipo, out var arquivo) || (tipo != "gestor-unico" && tipo.StartsWith("agegoias-") != (entidade == EmpresasAcesso.Agegoias)))
            throw new InvalidOperationException("Modelo indisponível para a entidade selecionada.");
        var modelo = Ler(arquivo);
        if (tipo == "ato-convocatorio-p2" && entidade == EmpresasAcesso.Agedoce)
        {
            var complemento = Ler("complementos_agedoce_ato2.json");
            var perguntas = modelo["perguntas"]!.AsArray();
            foreach (var substituicao in complemento["substituir"]!.AsArray())
            {
                var index = perguntas.Select((p, i) => (p, i)).Single(x => x.p?["item"]?.GetValue<string>() == substituicao!["item"]!.GetValue<string>()).i;
                perguntas[index] = substituicao!.DeepClone();
            }
            var antes32 = perguntas.Select((p, i) => (p, i)).Single(x => x.p?["item"]?.GetValue<string>() == "32").i;
            foreach (var secao in complemento["inserir_antes_32"]!.AsArray())
                perguntas.Insert(antes32++, secao!.DeepClone());
        }
        modelo["entidade"] = entidade;
        modelo["versao"] = Versao + ":" + entidade;
        return modelo;
    }

    private static JsonObject Ler(string arquivo)
    {
        // No publish o wwwroot acompanha a aplicacao; nos testes procura a raiz do projeto.
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(raiz.FullName, "wwwroot", "static")))
            raiz = raiz.Parent ?? throw new InvalidOperationException("Modelos do checklist não encontrados.");
        return JsonNode.Parse(File.ReadAllText(Path.Combine(raiz.FullName, "wwwroot", "static", arquivo)))!.AsObject();
    }

    public static void ValidarParte2(string tipo, string entidade, JsonElement perguntas, JsonElement marcos)
    {
        if (tipo != "ato-convocatorio-p2") return;
        var modelo = Obter(tipo, entidade);
        var elementos = modelo["perguntas"]!.AsArray().Where(p => p?["item"] != null).ToArray();
        if (perguntas.ValueKind != JsonValueKind.Array || perguntas.GetArrayLength() != elementos.Length)
            throw new InvalidOperationException("Os itens não correspondem ao modelo da entidade. Recarregue o checklist.");
        foreach (var (enviado, esperado) in perguntas.EnumerateArray().Zip(elementos))
        {
            var textos = esperado!["sub_perguntas"]!.AsArray().Select(p => p!["pergunta"]!.GetValue<string>());
            if (!enviado.TryGetProperty("titulo", out var titulo) || titulo.GetString() != esperado["elemento"]!.GetValue<string>()
                || !enviado.TryGetProperty("subPerguntas", out var subs) || subs.ValueKind != JsonValueKind.Array
                || !subs.EnumerateArray().Select(p => p.TryGetProperty("pergunta", out var t) ? t.GetString() : null).SequenceEqual(textos))
                throw new InvalidOperationException("As perguntas não correspondem ao modelo da entidade. Recarregue o checklist.");
        }
        var fases = modelo["perguntas"]!.AsArray().Where(p => p?["marco"] != null).Select(p => p!["marco"]!.GetValue<string>());
        if (marcos.ValueKind != JsonValueKind.Array || !marcos.EnumerateArray().Select(p => p.TryGetProperty("nome", out var n) ? n.GetString() : null).SequenceEqual(fases))
            throw new InvalidOperationException("Os marcos não correspondem ao modelo da entidade.");
    }

    public static string? NupValido(string? valor)
    {
        if (valor?.Length > 1000) throw new InvalidOperationException("Informe até 1000 caracteres nos NUPs do item.");
        return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }
}
