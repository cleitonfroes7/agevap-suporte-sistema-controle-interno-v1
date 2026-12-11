using System.Text.RegularExpressions;

namespace versaoCsharp.Services;

public static partial class ContratoGestaoCatalog
{
    public static IReadOnlyList<string> Extrair(string? valor) => (valor ?? "").Split([',', ';', '|', '\n'], StringSplitOptions.RemoveEmptyEntries)
        .Select(Normalizar).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.Ordinal).ToList();

    public static string Normalizar(string? valor)
    {
        var codigo = (valor ?? "").Trim().ToUpperInvariant();
        if (codigo.Length == 0) return "";
        return Separadores().Replace(codigo.Replace("-TRANSP", "_TRANSP"), "_").Trim('_');
    }

    public static string Rotulo(string codigo)
    {
        if (codigo == "OUTRAS_FONTES") return "Outras fontes";
        var partes = codigo.Split('_');
        return partes.Length >= 3 && int.TryParse(partes[^1], out _) && int.TryParse(partes[^2], out _)
            ? $"{string.Join(' ', partes[..^2])} {partes[^2]}/{partes[^1]}"
            : codigo.EndsWith("_TRANSP", StringComparison.Ordinal) ? Rotulo(codigo[..^7]) + " · TRANSP" : codigo.Replace('_', ' ');
    }

    [GeneratedRegex(@"[\s/]+")]
    private static partial Regex Separadores();
}
