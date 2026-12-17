using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public static class ChecklistModelos
{
    public const string Versao = "2026-12-14-entidades-1";
    public const string VersaoAtoParte2 = "2026-12-17-ato-p2-1";
    public const string VersaoAgedoceAto = "2026-12-17-agedoce-ato-v3";
    public static bool NupNoElemento(string? versao) => versao?.Contains("-agedoce-ato-v", StringComparison.Ordinal) == true;

    public static string VersaoPara(string tipo, string entidade) =>
        entidade == EmpresasAcesso.Agedoce && tipo is "ato-convocatorio-p2" or "ato-convocatorio-p3"
            ? VersaoAgedoceAto + ":" + entidade
            : (tipo == "ato-convocatorio-p2" ? VersaoAtoParte2 : Versao) + ":" + entidade;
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
            modelo = Ler("perguntas_agedoce_ato2.json");
        if (tipo == "ato-convocatorio-p3" && entidade == EmpresasAcesso.Agedoce)
            ContinuarParte3(modelo);
        modelo["entidade"] = entidade;
        modelo["versao"] = VersaoPara(tipo, entidade);
        return modelo;
    }

    private static void ContinuarParte3(JsonObject modelo)
    {
        var fimParte2 = Ler("perguntas_agedoce_ato2.json")["perguntas"]!.AsArray()
            .Where(p => p?["item"] != null).Max(p => int.Parse(p!["item"]!.GetValue<string>()));
        var registros = modelo["perguntas"]!.AsArray();
        var inicioParte3 = registros.Where(p => p?["item"] != null).Min(p => int.Parse(p!["item"]!.GetValue<string>()));
        var deslocamento = fimParte2 + 1 - inicioParte3;
        var grupo = new List<int>();
        foreach (var registro in registros)
        {
            if (registro?["item"] != null)
            {
                var numero = int.Parse(registro["item"]!.GetValue<string>()) + deslocamento;
                grupo.Add(numero);
                registro["item"] = numero.ToString();
                registro["elemento"] = Regex.Replace(registro["elemento"]!.GetValue<string>(), @"^\d+", numero.ToString());
                foreach (var sub in registro["sub_perguntas"]!.AsArray())
                    sub!["pergunta"] = Regex.Replace(sub["pergunta"]!.GetValue<string>(), @"^\d+(?=\.)", numero.ToString());
            }
            else if (registro?["marco"] != null && grupo.Count > 0)
            {
                var referencias = grupo.Count == 1 ? $"item {grupo[0]}" : $"itens {string.Join(", ", grupo.Take(grupo.Count - 1))} e {grupo[^1]}";
                registro["marco"] = registro["marco"]!.GetValue<string>().Trim() + " - " + referencias;
                grupo.Clear();
            }
        }
    }

    private static JsonObject Ler(string arquivo)
    {
        // No publish o wwwroot acompanha a aplicacao; nos testes procura a raiz do projeto.
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(raiz.FullName, "wwwroot", "static")))
            raiz = raiz.Parent ?? throw new InvalidOperationException("Modelos do checklist não encontrados.");
        return JsonNode.Parse(File.ReadAllText(Path.Combine(raiz.FullName, "wwwroot", "static", arquivo)))!.AsObject();
    }

    public static void ValidarEstrutura(string tipo, string entidade, JsonElement perguntas, JsonElement marcos)
    {
        if (tipo != "ato-convocatorio-p2" && !(tipo == "ato-convocatorio-p3" && entidade == EmpresasAcesso.Agedoce)) return;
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
            if (entidade == EmpresasAcesso.Agedoce && subs.EnumerateArray().Any(p => p.TryGetProperty("nup", out var nup)
                && nup.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(nup.GetString())))
                throw new InvalidOperationException("Neste fluxo da AGEDOCE, registre o NUP no item/documento, não nos subitens.");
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
