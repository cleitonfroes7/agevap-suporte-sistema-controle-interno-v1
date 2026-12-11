namespace versaoCsharp.Services;

public static class OrganogramaVinculos
{
    public const string DiretoriaAusente = "Diretoria não identificada";
    public const string EntidadeAusente = "Entidade não identificada";

    private static readonly IReadOnlyDictionary<string, OrganogramaUnidade> PorId =
        OrganogramaEstruturaCatalog.Nos.ToDictionary(n => n.Id, StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<string, OrganogramaUnidade> PorNome =
        OrganogramaEstruturaCatalog.Nos.Where(n => AreaOrganogramaCatalog.EhAreaOficial(n.Title))
            .ToDictionary(n => n.Title, StringComparer.OrdinalIgnoreCase);
    private static readonly IReadOnlyDictionary<string, string> EntidadesRegionais = new Dictionary<string, string>
    {
        ["super-agevap"] = "AGEVAP", ["super-agedoce"] = "AGEDOCE",
        ["super-agegrande"] = "AGEGRANDE", ["super-agegoias"] = "AGEGOIÁS"
    };

    public static OrganogramaVinculo Resolver(string? area)
    {
        var nome = AreaOrganogramaCatalog.NormalizarArea(area);
        if (nome == null || !PorNome.TryGetValue(nome, out var unidade))
            return new(DiretoriaAusente, EntidadeAusente, DiretoriaAusente, false, null);

        var caminho = new List<OrganogramaUnidade>();
        var visitados = new HashSet<string>(StringComparer.Ordinal);
        for (var atual = unidade; visitados.Add(atual.Id);)
        {
            caminho.Add(atual);
            if (atual.Parent == null || !PorId.TryGetValue(atual.Parent, out var pai)) break;
            atual = pai;
        }

        var diretoria = caminho.FirstOrDefault(n => n.Type == "diretoria")
            ?? caminho.FirstOrDefault(n => n.Id == "presidencia");
        var regional = caminho.FirstOrDefault(n => EntidadesRegionais.ContainsKey(n.Id));
        var nomeDiretoria = diretoria?.Title ?? DiretoriaAusente;
        var entidade = regional == null ? EntidadeAusente : EntidadesRegionais[regional.Id];
        return new(nomeDiretoria, entidade, regional == null ? nomeDiretoria : $"{nomeDiretoria} · {entidade}",
            unidade.Type == "diretoria", unidade.Id);
    }
}

public sealed record OrganogramaVinculo(string Diretoria, string Entidade, string DiretoriaEntidade,
    bool AreaDiretaNaDiretoria, string? UnidadeId);
