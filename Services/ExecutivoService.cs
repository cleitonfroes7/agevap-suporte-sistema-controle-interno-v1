using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;

namespace versaoCsharp.Services;

public sealed class ExecutivoService(AppDbContext db)
{
    public async Task<ExecutivoDados> ObterAsync(string? area, string? modalidade, DateTime? inicio, DateTime? fim,
        CancellationToken cancellationToken = default, string? contrato = null, string? situacao = null)
    {
        if (inicio.HasValue && fim.HasValue && inicio.Value.Date > fim.Value.Date)
            throw new ArgumentException("O início do período deve ser anterior ou igual ao fim.");

        var query = db.Checklists.AsNoTracking().AsSplitQuery().AsQueryable();
        if (inicio.HasValue) query = query.Where(c => c.DataCriacao >= inicio.Value.Date);
        if (fim.HasValue)
        {
            var limite = fim.Value.Date.AddDays(1);
            query = query.Where(c => c.DataCriacao < limite);
        }

        var dados = await query.OrderByDescending(c => c.DataCriacao).ThenByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id, c.ProcessoId, c.Tipo, c.Status, c.DataCriacao, c.Modalidade, c.AjustesConfirmados, c.Entidade,
                Numero = c.Processo != null ? c.Processo.Numero : "",
                Area = c.Processo != null ? c.Processo.Area : null,
                Competencia = c.Competencia,
                CompetenciaProcesso = c.Processo != null ? c.Processo.Competencia : null,
                Itens = c.Itens.Count(),
                Conformes = c.Itens.Count(i => i.Analise == "conforme"),
                NaoConformes = c.Itens.Count(i => i.Analise == "nao_conforme"),
                NaoSeAplica = c.Itens.Count(i => i.Analise == "nao_se_aplica"),
                Categorias = c.Itens.Where(i => i.Analise == "nao_conforme").Select(i => i.Categoria).ToList(),
                Fases = c.CronoAnalises.Select(f => new { f.Fase, f.DataInicio, f.DataFim, f.Duracao }).ToList()
            }).ToListAsync(cancellationToken);

        var areaFiltro = AreaOrganogramaCatalog.NormalizarAreaOuOriginal(area);
        var modalidadeFiltro = NormalizarModalidade(modalidade);
        var registros = dados.Select(c =>
        {
            var areaNormalizada = AreaOrganogramaCatalog.NormalizarAreaOuOriginal(c.Area);
            var vinculo = OrganogramaVinculos.Resolver(c.Area);
            var situacao = NormalizarSituacao(c.Status);
            var concluido = situacao == "Concluído";
            var pendencias = c.NaoConformes > 0 && !c.AjustesConfirmados;
            var resultado = !concluido ? (situacao == "Em preenchimento" ? "Em preenchimento" : "Situação não informada")
                : c.NaoConformes > 0 ? (c.AjustesConfirmados ? "Ajustes confirmados" : "Com pendências")
                : c.Conformes > 0 ? "Sem não conformidades"
                : c.NaoSeAplica > 0 ? "Somente não se aplica" : "Sem avaliação";
            var categorias = c.Categorias.GroupBy(valor => string.IsNullOrWhiteSpace(valor) ? "Sem categoria" : valor.Trim())
                .Select(g => new ExecutivoCategoria(g.Key, g.Count())).OrderByDescending(g => g.Quantidade).ThenBy(g => g.Categoria).ToList();
            var fases = c.Fases.Select(f => ExecutivoMetricas.Fase(f.Fase, f.DataInicio, f.DataFim, f.Duracao)).ToList();
            return new ExecutivoRegistro(c.Id, c.ProcessoId, c.Numero,
                string.IsNullOrWhiteSpace(areaNormalizada) ? "Área não informada" : areaNormalizada,
                NormalizarModalidade(c.Modalidade), c.Tipo, situacao, resultado, concluido, pendencias,
                c.Itens, c.Conformes, c.NaoConformes, c.NaoSeAplica,
                c.Itens - c.Conformes - c.NaoConformes - c.NaoSeAplica, c.DataCriacao, categorias)
            {
                Fases = fases,
                AjustesConfirmados = c.AjustesConfirmados,
                Diretoria = vinculo.Diretoria,
                Entidade = c.Entidade ?? vinculo.Entidade,
                DiretoriaEntidade = c.Entidade == null ? vinculo.DiretoriaEntidade : $"{vinculo.Diretoria} · {c.Entidade}",
                AreaDiretaNaDiretoria = vinculo.AreaDiretaNaDiretoria,
                TempoDias = ExecutivoMetricas.JanelaDias(fases),
                Incidencia = c.NaoConformes > 0 ? "Com não conformidades" : c.Conformes > 0 ? "Sem não conformidades" : "Sem avaliação aplicável",
                Contratos = ContratoGestaoCatalog.Extrair(string.IsNullOrWhiteSpace(c.Competencia) ? c.CompetenciaProcesso : c.Competencia)
            };
        }).Where(c => string.IsNullOrWhiteSpace(area) || c.Area == (area == "__SEM_AREA__" ? "Área não informada" : areaFiltro))
          .Where(c => string.IsNullOrWhiteSpace(modalidade) || c.Modalidade == modalidadeFiltro)
          .ToList();

        var contratosDisponiveis = registros.SelectMany(r => r.Contratos).Distinct().OrderBy(c => c)
            .Select(c => new ExecutivoContrato(c, ContratoGestaoCatalog.Rotulo(c))).ToList();
        var codigoContrato = ContratoGestaoCatalog.Normalizar(contrato);
        registros = registros.Where(r => string.IsNullOrWhiteSpace(contrato) || (contrato == "__SEM_CONTRATO__" ? r.Contratos.Count == 0 : r.Contratos.Contains(codigoContrato)))
            .Where(r => string.IsNullOrWhiteSpace(situacao) || (situacao == "concluido" ? r.Concluido : r.Situacao == "Em preenchimento")).ToList();

        var conformes = registros.Sum(c => c.Conformes);
        var avaliados = conformes + registros.Sum(c => c.NaoConformes);
        return new ExecutivoDados(new ExecutivoResumo(
            registros.Select(c => c.ProcessoId).Distinct().Count(), registros.Count, registros.Count(c => c.Concluido),
            registros.Count(c => c.ComPendencias), avaliados, avaliados == 0 ? null : Math.Round(conformes * 100.0 / avaliados, 2),
            registros.Sum(c => c.NaoConformes), registros.Count(c => c.Area == "Área não informada"),
            registros.Count(c => !c.DataCriacao.HasValue))
            {
                Conformes = conformes, NaoSeAplica = registros.Sum(r => r.NaoSeAplica), SemResposta = registros.Sum(r => r.SemResposta),
                TotalItens = registros.Sum(r => r.Itens), SemContrato = registros.Count(r => r.Contratos.Count == 0),
                MultiplosContratos = registros.Count(r => r.Contratos.Count > 1)
            }, registros, ExecutivoMetricas.Analisar(registros)) { ContratosDisponiveis = contratosDisponiveis };
    }

    private static string NormalizarSituacao(string? status) => (status ?? "").Trim().ToLowerInvariant().Replace(' ', '_') switch
    {
        "concluido" or "concluído" => "Concluído",
        "em_preenchimento" or "andamento" or "em_andamento" or "pendente" or "pausado" or "nao_iniciado" or "incompleto" => "Em preenchimento",
        _ => "Não informado"
    };

    private static string NormalizarModalidade(string? valor)
    {
        var texto = (valor ?? "").Trim();
        var chave = new string(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
            .ToLowerInvariant().Replace('_', '-').Replace(' ', '-');
        return chave switch
        {
            "ato-convocatorio" => "Ato Convocatório",
            "pedido-cotacao" or "pedido-de-cotacao" => "Pedido de Cotação",
            "agegoias-consulta" or "consulta-de-precos" => "Consulta de Preços",
            "agegoias-selecao" or "selecao-de-propostas" => "Seleção de Propostas",
            "dispensa" => "Dispensa",
            "inexigibilidade" => "Inexigibilidade",
            "" => "Modalidade não informada",
            _ => texto
        };
    }
}

public sealed record ExecutivoCategoria(string Categoria, int Quantidade);
public sealed record ExecutivoRegistro(int Id, int ProcessoId, string NumeroProcesso, string Area, string Modalidade,
    string Tipo, string Situacao, string Resultado, bool Concluido, bool ComPendencias,
    int Itens, int Conformes, int NaoConformes, int NaoSeAplica, int SemResposta, DateTime? DataCriacao,
    IReadOnlyList<ExecutivoCategoria> Categorias)
{
    public IReadOnlyList<ExecutivoFase> Fases { get; init; } = [];
    public double? TempoDias { get; init; }
    public bool AjustesConfirmados { get; init; }
    public string Diretoria { get; init; } = OrganogramaVinculos.DiretoriaAusente;
    public string Entidade { get; init; } = OrganogramaVinculos.EntidadeAusente;
    public string DiretoriaEntidade { get; init; } = OrganogramaVinculos.DiretoriaAusente;
    public bool AreaDiretaNaDiretoria { get; init; }
    public string Incidencia { get; init; } = "Sem avaliação aplicável";
    public IReadOnlyList<string> Contratos { get; init; } = [];
}
public sealed record ExecutivoResumo(int Processos, int Checklists, int Concluidos, int ComPendencias,
    int ItensAvaliados, double? TaxaConformidade, int NaoConformidades, int SemArea, int SemData)
{
    public int Conformes { get; init; }
    public int NaoSeAplica { get; init; }
    public int SemResposta { get; init; }
    public int TotalItens { get; init; }
    public int SemContrato { get; init; }
    public int MultiplosContratos { get; init; }
}
public sealed record ExecutivoContrato(string Codigo, string Rotulo);
public sealed record ExecutivoDados(ExecutivoResumo Resumo, IReadOnlyList<ExecutivoRegistro> Registros, ExecutivoAnalises Analises)
{
    public IReadOnlyList<ExecutivoContrato> ContratosDisponiveis { get; init; } = [];
}
