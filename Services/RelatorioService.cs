using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;

namespace versaoCsharp.Services;

// Reuses the executive dashboard's definitions; it never changes source records.
public sealed class RelatorioService(AppDbContext db, TimeProvider clock)
{
    public async Task<RelatorioResultado> GerarAsync(int dias, string? modalidade, CancellationToken cancellationToken = default,
        bool todoPeriodo = false, string? area = null, string? contrato = null)
    {
        if (dias is < 1 or > 3650)
            throw new ArgumentException("Informe um período entre 1 e 3650 dias.");

        var agora = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"));
        var fim = agora.Date;
        DateTime? inicio = todoPeriodo ? null : fim.AddDays(1 - dias);
        var filtroModalidade = string.Equals(modalidade?.Trim(), "todos", StringComparison.OrdinalIgnoreCase) ? null : modalidade;
        var dados = await new ExecutivoService(db).ObterAsync(area, filtroModalidade, inicio,
            todoPeriodo ? null : fim, cancellationToken, contrato);
        var rows = dados.Registros;
        var analises = dados.Analises;
        var modalidades = analises.Modalidades.Select(m => new ModalidadeRelatorio(m.Grupo, m.Processos, m.Checklists,
            m.ItensAvaliados, m.ItensNc, m.TaxaNc ?? 0)).ToList();
        var fases = analises.Fases.Select(f => new FaseRelatorio(f.Fase, f.Medicoes, f.MediaDias)).ToList();

        // Confirmation is a checklist event, not the duration of an individual correction.
        var ids = rows.Where(r => r.NaoConformes > 0).Select(r => r.Id).ToList();
        var confirmados = await db.Checklists.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.AjustesConfirmados && c.DataCriacao.HasValue && c.AjustesConfirmadosEm.HasValue)
            .Select(c => new { c.Id, c.DataCriacao, c.AjustesConfirmadosEm }).ToListAsync(cancellationToken);
        var modalidadesPorId = rows.ToDictionary(r => r.Id, r => r.Modalidade);
        var confirmacoes = confirmados.Where(c => c.AjustesConfirmadosEm!.Value.Date >= c.DataCriacao!.Value.Date
                && c.AjustesConfirmadosEm.Value <= agora.DateTime
                && (c.AjustesConfirmadosEm.Value.Date - c.DataCriacao.Value.Date).TotalDays <= 3650)
            .GroupBy(c => modalidadesPorId[c.Id]).Select(g =>
            {
                var duracoes = g.Select(c => (c.AjustesConfirmadosEm!.Value.Date - c.DataCriacao!.Value.Date).TotalDays).ToList();
                return new ConfirmacaoRelatorio(g.Key, duracoes.Count, Math.Round(duracoes.Average(), 2), duracoes.Min(), duracoes.Max());
            }).OrderBy(c => c.Modalidade).ToList();

        var processos = rows.GroupBy(r => r.ProcessoId).Select(g =>
        {
            var checks = g.ToList();
            var nc = checks.Sum(r => r.NaoConformes);
            var pendentes = checks.Count(r => r.ComPendencias);
            return new ProcessoRelatorio(g.Key, checks[0].NumeroProcesso,
                string.Join(" / ", checks.Select(r => r.Area).Distinct()),
                string.Join(" / ", checks.Select(r => r.Modalidade).Distinct()), checks.Count,
                checks.Count(r => !r.Concluido), nc, pendentes,
                ExecutivoMetricas.JanelaDias(checks.SelectMany(r => r.Fases).ToList()),
                pendentes > 0 ? "NC sem confirmação de ajustes" : nc > 0 ? "Ajustes confirmados nos checklists com NC"
                    : checks.Any(r => r.Conformes > 0) ? "Sem NC registrada" : "Sem avaliação aplicável");
        }).OrderByDescending(p => p.Pendencias > 0).ThenByDescending(p => p.ItensNc)
            .ThenByDescending(p => p.JanelaDias).ThenBy(p => p.Numero).ToList();

        var resumo = dados.Resumo;
        return new RelatorioResultado(inicio ?? rows.Where(r => r.DataCriacao.HasValue).Select(r => r.DataCriacao!.Value.Date).DefaultIfEmpty(fim).Min(), fim,
            new ResumoRelatorio(resumo.Processos, resumo.Checklists, resumo.Concluidos, resumo.Checklists - resumo.Concluidos,
                resumo.ItensAvaliados, resumo.Conformes, resumo.NaoConformidades, resumo.TaxaConformidade ?? 0), modalidades, fases, confirmacoes)
        {
            TodoPeriodo = todoPeriodo, GeradoEm = agora, Executivo = dados, Processos = processos,
            ModalidadeFiltro = string.IsNullOrWhiteSpace(filtroModalidade) ? "Todas as modalidades" : filtroModalidade,
            AreaFiltro = string.IsNullOrWhiteSpace(area) ? "Todas as áreas" : area == "__SEM_AREA__" ? "Sem área" : AreaOrganogramaCatalog.NormalizarAreaOuOriginal(area)!,
            ContratoFiltro = string.IsNullOrWhiteSpace(contrato) ? "Todos os contratos" : contrato == "__SEM_CONTRATO__" ? "Sem contrato" : ContratoGestaoCatalog.Rotulo(ContratoGestaoCatalog.Normalizar(contrato))
        };
    }
}

public sealed record ResumoRelatorio(int Processos, int Checklists, int Concluidos, int EmPreenchimento,
    int ItensAvaliados, int Conformes, int NaoConformes, double TaxaConformidade);
public sealed record ModalidadeRelatorio(string Modalidade, int Processos, int Checklists,
    int ItensAvaliados, int NaoConformes, double TaxaNaoConformidade);
public sealed record FaseRelatorio(string Fase, int Registros, double MediaDias);
public sealed record ConfirmacaoRelatorio(string Modalidade, int Confirmacoes, double MediaDias, double MinimoDias, double MaximoDias);
public sealed record ProcessoRelatorio(int ProcessoId, string Numero, string Area, string Modalidade, int Checklists,
    int EmPreenchimento, int ItensNc, int Pendencias, double? JanelaDias, string Situacao);
public sealed record RelatorioResultado(DateTime Inicio, DateTime Fim, ResumoRelatorio Resumo,
    IReadOnlyList<ModalidadeRelatorio> Modalidades, IReadOnlyList<FaseRelatorio> Fases, IReadOnlyList<ConfirmacaoRelatorio> Confirmacoes)
{
    public bool TodoPeriodo { get; init; }
    public DateTimeOffset GeradoEm { get; init; }
    public ExecutivoDados Executivo { get; init; } = null!;
    public IReadOnlyList<ProcessoRelatorio> Processos { get; init; } = [];
    public string ModalidadeFiltro { get; init; } = "Todas as modalidades";
    public string AreaFiltro { get; init; } = "Todas as áreas";
    public string ContratoFiltro { get; init; } = "Todos os contratos";
}

public sealed record RelatorioDocumento(RelatorioResultado Dados, string Tipo, string Emitente, string Usuario,
    IReadOnlyList<RelatorioLogo> Logos)
{
    public string Titulo => Tipo switch { "nao-conformidades" => "Não conformidades", "cronoanalitico" => "Cronoanálise", _ => "Contratações em análise" };
}
public sealed record RelatorioLogo(string Nome, string DataUri);
