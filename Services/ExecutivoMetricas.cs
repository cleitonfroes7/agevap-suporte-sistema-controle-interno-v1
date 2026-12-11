namespace versaoCsharp.Services;

// The checklist is the common key for quality and chronology. Durations are calendar days.
public static class ExecutivoMetricas
{
    private static bool DataValida(DateTime? data) => data?.Year is >= 2000 and <= 2100;
    private static double? Arredondar(double? valor) => valor.HasValue ? Math.Round(valor.Value, 2) : null;
    private static double? Taxa(int quantidade, int baseAvaliada) => baseAvaliada > 0 ? Math.Round(100.0 * quantidade / baseAvaliada, 2) : null;

    public static ExecutivoFase Fase(string nome, DateTime? inicio, DateTime? fim, int? informada)
    {
        var nomeNormalizado = string.IsNullOrWhiteSpace(nome) ? "Fase não informada" : nome.Trim();
        if (inicio.HasValue && !DataValida(inicio) || fim.HasValue && !DataValida(fim))
            return new(nomeNormalizado, inicio, fim, null, "datas inválidas");
        // A reversed interval must not be rescued by a stale stored duration.
        if (DataValida(inicio) && DataValida(fim))
        {
            var dias = (fim!.Value.Date - inicio!.Value.Date).TotalDays;
            return new(nomeNormalizado, inicio, fim, dias is >= 0 and <= 3650 ? dias : null, "datas");
        }
        return new(nomeNormalizado, inicio, fim, informada is >= 0 and <= 3650 ? informada.Value : null, "duração informada");
    }

    public static double? JanelaDias(IReadOnlyList<ExecutivoFase> fases)
    {
        var validas = fases.Where(f => f.Dias.HasValue && DataValida(f.Inicio) && DataValida(f.Fim) && f.Fim!.Value.Date >= f.Inicio!.Value.Date).ToList();
        if (validas.Count == 0) return null;
        var dias = (validas.Max(f => f.Fim!.Value.Date) - validas.Min(f => f.Inicio!.Value.Date)).TotalDays;
        return dias is >= 0 and <= 3650 ? dias : null;
    }

    public static double? Percentil(IEnumerable<double> valores, double percentil)
    {
        var ordenados = valores.OrderBy(v => v).ToArray();
        if (ordenados.Length == 0) return null;
        var posicao = (ordenados.Length - 1) * percentil;
        var inferior = (int)Math.Floor(posicao);
        var superior = (int)Math.Ceiling(posicao);
        return Math.Round(ordenados[inferior] + (ordenados[superior] - ordenados[inferior]) * (posicao - inferior), 2);
    }

    public static ExecutivoAnalises Analisar(IReadOnlyList<ExecutivoRegistro> registros)
    {
        var tempos = registros.Where(r => r.TempoDias.HasValue).Select(r => r.TempoDias!.Value).ToList();
        var fases = registros.SelectMany(r => r.Fases.Select(f => new { Registro = r, Fase = f })).ToList();
        var fasesValidas = fases.Where(f => f.Fase.Dias.HasValue).ToList();
        var porFase = fasesValidas.GroupBy(f => f.Fase.Nome).Select(g =>
        {
            var valores = g.Select(f => f.Fase.Dias!.Value).ToList();
            var checks = g.Select(f => f.Registro).DistinctBy(r => r.Id).ToList();
            return new ExecutivoTempoFase(g.Key, g.Count(), checks.Count, valores.Sum(), Math.Round(valores.Average(), 2),
                Percentil(valores, .5)!.Value, Percentil(valores, .9)!.Value,
                checks.Count(r => r.NaoConformes > 0), checks.Select(r => r.Id).ToList());
        }).OrderByDescending(f => f.P90Dias).ThenByDescending(f => f.MediaDias).ThenBy(f => f.Fase).ToList();

        var categorias = registros.SelectMany(r => r.Categorias.Select(c => new { r.Id, r.ProcessoId, c.Categoria, c.Quantidade }))
            .GroupBy(c => c.Categoria).Select(g => new ExecutivoCategoriaComparada(g.Key, g.Sum(c => c.Quantidade), g.Select(c => c.Id).Distinct().Count()) { Processos = g.Select(c => c.ProcessoId).Distinct().Count(), Ids = g.Select(c => c.Id).Distinct().ToList() })
            .OrderByDescending(c => c.ItensNc).ThenBy(c => c.Categoria).ToList();
        var acumulado = 0;
        var totalNc = categorias.Sum(c => c.ItensNc);
        categorias = categorias.Select(c => { acumulado += c.ItensNc; return c with { Participacao = Taxa(c.ItensNc, totalNc), Acumulado = Taxa(acumulado, totalNc) }; }).ToList();
        var contratos = registros.SelectMany(r => r.Contratos.Select(c => new { Codigo = c, Registro = r }))
            .GroupBy(c => c.Codigo).Select(g => Comparar(ContratoGestaoCatalog.Rotulo(g.Key), g.Select(c => c.Registro).DistinctBy(r => r.Id)))
            .OrderByDescending(c => c.ItensNc).ThenBy(c => c.Grupo).ToList();
        if (registros.Any(r => r.Contratos.Count == 0)) contratos.Add(Comparar("Contrato não informado", registros.Where(r => r.Contratos.Count == 0)));
        var comparacao = registros.Where(r => r.Conformes + r.NaoConformes > 0)
            .GroupBy(r => r.NaoConformes > 0 ? "Com não conformidades" : "Sem não conformidades")
            .Select(g => Comparar(g.Key, g)).OrderBy(g => g.Grupo).ToList();
        var evolucao = registros.Where(r => r.DataCriacao.HasValue)
            .GroupBy(r => r.DataCriacao!.Value.ToString("yyyy-MM"))
            .Select(g => Comparar(g.Key, g)).OrderBy(g => g.Grupo).ToList();

        return new(registros.Count(r => r.NaoConformes > 0), Taxa(registros.Sum(r => r.NaoConformes), registros.Sum(r => r.Conformes + r.NaoConformes)),
            tempos.Count, tempos.Count > 0 ? Arredondar(tempos.Average()) : null, Percentil(tempos, .5), Percentil(tempos, .9),
            registros.Count - tempos.Count, fases.Count - fasesValidas.Count,
            registros.Count(r => r.Fases.Any(f => f.Dias.HasValue && (!DataValida(f.Inicio) || !DataValida(f.Fim)))),
            Ranking(registros, r => r.Area), Ranking(registros, r => r.Modalidade), Ranking(registros, r => r.Tipo),
            porFase, categorias, comparacao, evolucao) { Contratos = contratos };
    }

    private static List<ExecutivoComparacao> Ranking(IReadOnlyList<ExecutivoRegistro> registros, Func<ExecutivoRegistro, string> chave) =>
        registros.GroupBy(chave).Select(g => Comparar(string.IsNullOrWhiteSpace(g.Key) ? "Não informado" : g.Key, g))
            .OrderByDescending(g => g.ItensNc).ThenByDescending(g => g.TaxaNc).ThenBy(g => g.Grupo).ToList();

    private static ExecutivoComparacao Comparar(string grupo, IEnumerable<ExecutivoRegistro> registros)
    {
        var rows = registros.ToList();
        var tempos = rows.Where(r => r.TempoDias.HasValue).Select(r => r.TempoDias!.Value).ToList();
        var avaliados = rows.Sum(r => r.Conformes + r.NaoConformes);
        var nc = rows.Sum(r => r.NaoConformes);
        return new(grupo, rows.Count, rows.Select(r => r.ProcessoId).Distinct().Count(), rows.Count(r => r.NaoConformes > 0),
            avaliados, nc, Taxa(nc, avaliados), rows.Count(r => r.ComPendencias), tempos.Count,
            tempos.Count > 0 ? Arredondar(tempos.Average()) : null, Percentil(tempos, .5), Percentil(tempos, .9), rows.Select(r => r.Id).ToList());
    }
}

public sealed record ExecutivoFase(string Nome, DateTime? Inicio, DateTime? Fim, double? Dias, string Origem);
public sealed record ExecutivoTempoFase(string Fase, int Medicoes, int Checklists, double TotalDias, double MediaDias,
    double MedianaDias, double P90Dias, int ChecklistsComNc, IReadOnlyList<int> Ids);
public sealed record ExecutivoComparacao(string Grupo, int Checklists, int Processos, int ChecklistsComNc, int ItensAvaliados,
    int ItensNc, double? TaxaNc, int Pendencias, int ComTempo, double? MediaDias, double? MedianaDias, double? P90Dias, IReadOnlyList<int> Ids)
{
    public int ItensConformes => ItensAvaliados - ItensNc;
    public double? TaxaConformidade => ItensAvaliados > 0 ? Math.Round(100.0 * ItensConformes / ItensAvaliados, 2) : null;
}
public sealed record ExecutivoCategoriaComparada(string Categoria, int ItensNc, int Checklists)
{
    public int Processos { get; init; }
    public double? Participacao { get; init; }
    public double? Acumulado { get; init; }
    public IReadOnlyList<int> Ids { get; init; } = [];
}
public sealed record ExecutivoAnalises(int ChecklistsComNc, double? TaxaNc, int ChecklistsComTempo, double? TempoMedioDias,
    double? MedianaDias, double? P90Dias, int SemJanelaValida, int FasesSemDuracao, int ChecklistsComDuracaoSemDatas,
    IReadOnlyList<ExecutivoComparacao> Areas, IReadOnlyList<ExecutivoComparacao> Modalidades, IReadOnlyList<ExecutivoComparacao> Tipos,
    IReadOnlyList<ExecutivoTempoFase> Fases, IReadOnlyList<ExecutivoCategoriaComparada> Categorias,
    IReadOnlyList<ExecutivoComparacao> ComparacaoNc, IReadOnlyList<ExecutivoComparacao> Evolucao)
{
    public IReadOnlyList<ExecutivoComparacao> Contratos { get; init; } = [];
}
