using Microsoft.EntityFrameworkCore;
using versaoCsharp.Services;
using Xunit;

namespace ControleInterno.Tests;

public sealed class OrganogramaVinculosTests
{
    [Theory]
    [InlineData("Gerência CEIVAP", "Diretoria de Gestão", "AGEVAP")]
    [InlineData("CBHS", "Diretoria de Gestão", "AGEVAP")]
    [InlineData("GUANDU-BIG", "Diretoria de Gestão", "AGEVAP")]
    [InlineData("Gerência BG", "Diretoria de Gestão", "AGEVAP")]
    [InlineData("Gerência PS1/PS2", "Diretoria de Gestão", "AGEVAP")]
    [InlineData("AGEDOCE", "Diretoria de Gestão", "AGEDOCE")]
    [InlineData("Gerência de Atendimento aos Comitês - AGEDOCE", "Diretoria de Gestão", "AGEDOCE")]
    [InlineData("Gerência de Atendimento aos Comitês - AGEGRANDE", "Diretoria de Gestão", "AGEGRANDE")]
    [InlineData("Gerência de Fundos Ambientais", "Diretoria de Gestão", "AGEGOIÁS")]
    [InlineData("Gerência de Fundos e Recursos Hídricos", "Diretoria de Gestão", "AGEGOIÁS")]
    public void EntidadeSegueSomenteOVinculoRegionalDaArea(string area, string diretoria, string entidade)
    {
        var vinculo = OrganogramaVinculos.Resolver(area);
        Assert.Equal(diretoria, vinculo.Diretoria);
        Assert.Equal(entidade, vinculo.Entidade);
        Assert.Equal($"{diretoria} · {entidade}", vinculo.DiretoriaEntidade);
        Assert.False(vinculo.AreaDiretaNaDiretoria);
    }

    [Theory]
    [InlineData("Gerência Administrativa", "Diretoria Administrativo-Financeira")]
    [InlineData("Gerência Financeira", "Diretoria Administrativo-Financeira")]
    [InlineData("Gerência de Obras", "Diretoria de Obras, Projetos e Estudos")]
    [InlineData("Gerência de Planejamento", "Diretoria de Planejamento e Ações Estratégicas")]
    [InlineData("Gerência de Ações Estratégicas", "Diretoria de Planejamento e Ações Estratégicas")]
    [InlineData("Gerência de Comunicação", "Presidência")]
    public void AreasCentraisMantemADiretoriaOuPresidenciaSemInventarEntidade(string area, string diretoria)
    {
        var vinculo = OrganogramaVinculos.Resolver(area);
        Assert.Equal(diretoria, vinculo.Diretoria);
        Assert.Equal(OrganogramaVinculos.EntidadeAusente, vinculo.Entidade);
        Assert.Equal(diretoria, vinculo.DiretoriaEntidade);
    }

    [Theory]
    [InlineData("DIPLAE")]
    [InlineData("Planejamento e Ações Estratégicas")]
    [InlineData("Diretoria de Planejamento e Ações Estratégicas")]
    public void DiplaePermaneceComoAreaDaPropriaDiretoria(string area)
    {
        var vinculo = OrganogramaVinculos.Resolver(area);
        Assert.True(vinculo.AreaDiretaNaDiretoria);
        Assert.Equal("dir-planejamento", vinculo.UnidadeId);
        Assert.Equal("Diretoria de Planejamento e Ações Estratégicas", vinculo.Diretoria);
        Assert.Equal(OrganogramaVinculos.EntidadeAusente, vinculo.Entidade);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Área não informada")]
    [InlineData("Setor legado sem vínculo")]
    public void AreaAusenteOuNaoMapeadaNaoRecebeVinculoPorSuposicao(string? area)
    {
        var vinculo = OrganogramaVinculos.Resolver(area);
        Assert.Null(vinculo.UnidadeId);
        Assert.Equal(OrganogramaVinculos.DiretoriaAusente, vinculo.Diretoria);
        Assert.Equal(OrganogramaVinculos.EntidadeAusente, vinculo.Entidade);
    }

    [Fact]
    public void TodasAsAreasOficiaisEstaoNaMesmaArvoreUsadaPeloOrganograma()
    {
        var nodes = OrganogramaEstruturaCatalog.Nos.ToDictionary(n => n.Id);
        Assert.All(AreaOrganogramaCatalog.AreasOficiais, area => Assert.NotNull(OrganogramaVinculos.Resolver(area).UnidadeId));
        foreach (var node in nodes.Values)
        {
            var path = new HashSet<string>();
            for (var current = node; ; current = nodes[current.Parent!])
            {
                Assert.True(path.Add(current.Id), $"Ciclo na unidade {current.Id}");
                if (current.Parent == null) break;
                Assert.True(nodes.ContainsKey(current.Parent));
            }
        }
        Assert.Single(nodes.Values, n => n.Parent == null);
    }

    [Fact]
    public async Task ApiExecutivaUsaAreaDoProcessoEMantemContagensSemInferirEntidadeDoContrato()
    {
        using var fixture = new DatabaseFixture();
        await fixture.ChecklistAsync(completo: true);
        var processo = await fixture.Db.Processos.AsTracking().SingleAsync();
        processo.Area = "DIPLAE";
        var checklist = await fixture.Db.Checklists.AsTracking().SingleAsync();
        checklist.Competencia = "INEA_069_22";
        await fixture.Db.SaveChangesAsync();
        var dados = await new ExecutivoService(fixture.Db).ObterAsync(null, null, null, null);
        var registro = Assert.Single(dados.Registros);
        Assert.True(registro.AreaDiretaNaDiretoria);
        Assert.Equal(registro.Area, registro.Diretoria);
        Assert.Equal(OrganogramaVinculos.EntidadeAusente, registro.Entidade);
        Assert.Equal(1, dados.Resumo.Conformes);
        Assert.Equal(1, dados.Resumo.ItensAvaliados);
    }
}
