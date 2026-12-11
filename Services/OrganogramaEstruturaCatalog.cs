namespace versaoCsharp.Services;

// Shared by the rendered organogram and executive hierarchy resolution.
public static class OrganogramaEstruturaCatalog
{
    public static IReadOnlyList<OrganogramaUnidade> Nos { get; } = Array.AsReadOnly<OrganogramaUnidade>([
        new("assembleia", "Assembleia Geral", "governanca", "institucional", "Instância máxima", "Instância superior de deliberação institucional.", "Ponto máximo da hierarquia institucional.", null),
        new("conselho-admin", "Conselho de Administração", "governanca", "institucional", "Governança estratégica", "Conduz a governança administrativa da estrutura institucional.", "Conecta a instância máxima à gestão executiva.", "assembleia"),
        new("conselho-fiscal", "Conselho Fiscal", "governanca", "institucional", "Controle fiscal", "Órgão colegiado de acompanhamento e fiscalização.", "Atua como apoio de controle na estrutura superior.", "conselho-admin"),
        new("controladoria", "Controladoria", "presidencia", "institucional", "Controle central", "Unidade vinculada à alta governança com papel de controle e supervisão.", "Sustenta o monitoramento institucional.", "conselho-admin"),
        new("presidencia", "Presidência", "presidencia", "institucional", "Chefia máxima executiva", "Centro executivo do organograma, conectando governança superior, assessorias e diretorias.", "Articula conselhos, diretorias e operação institucional.", "conselho-admin"),
        new("assessoria-presidencia", "Assessoria", "presidencia", "institucional", "Apoio da presidência", "Assessoria direta da presidência para suporte institucional e técnico.", "Unidade de apoio imediato da presidência.", "presidencia"),
        new("dir-gestao", "Diretoria de Gestão", "diretoria", "institucional", "Diretoria executiva", "Diretoria responsável pela gestão institucional e pelas superintendências regionais vinculadas.", "Concentra a coordenação da gestão e das superintendências.", "presidencia"),
        new("dir-adm-fin", "Diretoria Administrativo-Financeira", "diretoria", "institucional", "Diretoria executiva", "Diretoria com foco administrativo, financeiro e de suporte operacional.", "Coordena administração, finanças e rotinas de suporte.", "presidencia"),
        new("dir-obras", "Diretoria de Obras, Projetos e Estudos", "diretoria", "institucional", "Diretoria executiva", "Diretoria responsável por obras, projetos técnicos e estudos especializados.", "Agrupa as frentes técnicas de obras e projetos.", "presidencia"),
        new("dir-planejamento", "Diretoria de Planejamento e Ações Estratégicas", "diretoria", "institucional", "Diretoria executiva", "Diretoria dedicada ao planejamento institucional e às ações estratégicas.", "Lidera planejamento e ações estruturantes.", "presidencia"),
        new("assessoria-gestao", "Assessoria", "planejada", "planejada", "Apoio da diretoria", "Assessoria prevista para a Diretoria de Gestão.", "Mantida no desenho como estrutura futura.", "dir-gestao"),
        new("assessoria-adm-fin", "Assessoria", "planejada", "planejada", "Apoio da diretoria", "Assessoria prevista para a Diretoria Administrativo-Financeira.", "Mantida no desenho como estrutura futura.", "dir-adm-fin"),
        new("assessoria-obras", "Assessoria", "implementada", "implementada", "Apoio da diretoria", "Assessoria vinculada à Diretoria de Obras, Projetos e Estudos.", "Apoio técnico direto da diretoria.", "dir-obras"),
        new("assessoria-planejamento", "Assessoria", "implementada", "implementada", "Apoio da diretoria", "Assessoria vinculada à Diretoria de Planejamento e Ações Estratégicas.", "Apoio próximo às ações estratégicas.", "dir-planejamento"),
        new("super-agevap", "Superintendência Regional AGEVAP", "planejada", "planejada", "Superintendência regional", "Estrutura regional AGEVAP mapeada e mantida visível como unidade ainda não implantada.", "Superintendência prevista na arquitetura institucional.", "dir-gestao"),
        new("super-agedoce", "Superintendência Regional AGEDOCE", "implementada", "implementada", "Superintendência regional", "Superintendência regional AGEDOCE atualmente implantada.", "Estrutura regional ativa no desenho institucional.", "dir-gestao"),
        new("super-agegrande", "Superintendência Regional AGEGRANDE", "implementada", "implementada", "Superintendência regional", "Superintendência regional AGEGRANDE atualmente implantada.", "Estrutura regional ativa no desenho institucional.", "dir-gestao"),
        new("super-agegoias", "Superintendência Regional AGEGOIÁS", "implementada", "implementada", "Superintendência regional", "Superintendência regional AGEGOIÁS atualmente implantada.", "Estrutura regional ativa no desenho institucional.", "dir-gestao"),
        new("ger-comunicacao", "Gerência de Comunicação", "implementada", "implementada", "Gerência", "Gerência de comunicação vinculada diretamente à Presidência.", "Frente institucional de comunicação.", "presidencia"),
        new("ger-ceivap", "Gerência CEIVAP", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEVAP.", "Unidade operacional já implantada.", "super-agevap"),
        new("ger-cbhs", "Gerência CBHs", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEVAP.", "Unidade operacional já implantada.", "super-agevap"),
        new("ger-guandu-big", "Gerência Guandu-BIG", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEVAP.", "Unidade operacional já implantada.", "super-agevap"),
        new("ger-bg", "Gerência BG", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEVAP.", "Unidade operacional já implantada.", "super-agevap"),
        new("ger-ps1-ps2", "Gerência PS1/PS2", "planejada", "planejada", "Gerência", "Gerência prevista na estrutura regional AGEVAP.", "Mantida visível como unidade ainda não implantada.", "super-agevap"),
        new("ger-comites-agedoce", "Gerência de Atendimento aos Comitês - AGEDOCE", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEDOCE.", "Atendimento institucional aos comitês.", "super-agedoce"),
        new("ger-comites-agegrande", "Gerência de Atendimento aos Comitês - AGEGRANDE", "planejada", "planejada", "Gerência", "Gerência prevista para a estrutura regional AGEGRANDE.", "Área mapeada para implantação futura.", "super-agegrande"),
        new("ger-fundos-rh", "Gerência de Fundos e Recursos Hídricos", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEGOIÁS.", "Coordena fundos e recursos hídricos.", "super-agegoias"),
        new("ger-fundos-ambientais", "Gerência de Fundos Ambientais", "implementada", "implementada", "Gerência", "Gerência vinculada à estrutura regional AGEGOIÁS.", "Coordena fundos ambientais.", "super-agegoias"),
        new("ger-administrativa", "Gerência Administrativa", "implementada", "implementada", "Gerência", "Gerência administrativa vinculada à Diretoria Administrativo-Financeira.", "Suporte administrativo central.", "dir-adm-fin"),
        new("ger-financeira", "Gerência Financeira", "implementada", "implementada", "Gerência", "Gerência financeira vinculada à Diretoria Administrativo-Financeira.", "Coordena a frente financeira executiva.", "dir-adm-fin"),
        new("ger-recursos-hidricos", "Gerência de Recursos Hídricos", "planejada", "planejada", "Gerência", "Gerência prevista na Diretoria de Obras, Projetos e Estudos.", "Unidade ainda não implantada.", "dir-obras"),
        new("ger-meio-ambiente", "Gerência de Meio Ambiente", "planejada", "planejada", "Gerência", "Gerência prevista na Diretoria de Obras, Projetos e Estudos.", "Unidade ainda não implantada.", "dir-obras"),
        new("ger-obras", "Gerência de Obras", "implementada", "implementada", "Gerência", "Gerência de obras vinculada à Diretoria de Obras, Projetos e Estudos.", "Unidade operacional implantada.", "dir-obras"),
        new("ger-projetos", "Gerência de Projetos", "planejada", "planejada", "Gerência", "Gerência prevista na Diretoria de Obras, Projetos e Estudos.", "Unidade ainda não implantada.", "dir-obras"),
        new("ger-planejamento", "Gerência de Planejamento", "planejada", "planejada", "Gerência", "Gerência prevista na Diretoria de Planejamento e Ações Estratégicas.", "Unidade ainda não implantada.", "dir-planejamento"),
        new("ger-acoes-estrategicas", "Gerência de Ações Estratégicas", "planejada", "planejada", "Gerência", "Gerência prevista na Diretoria de Planejamento e Ações Estratégicas.", "Unidade ainda não implantada.", "dir-planejamento"),
        new("agedoce-ger-tecnica", "AGEDOCE - Gerência Técnica", "implementada", "implementada", "Gerência", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "super-agedoce"),
        new("agedoce-coord-tecnica", "AGEDOCE - Coordenação Técnica", "implementada", "implementada", "Coordenação", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "agedoce-ger-tecnica"),
        new("agedoce-ger-apoio-cbhs", "AGEDOCE - Gerência de Apoio aos CBHs", "implementada", "implementada", "Gerência", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "super-agedoce"),
        new("agedoce-coord-apoio-cbhs", "AGEDOCE - Coordenação de Apoio aos CBHs", "implementada", "implementada", "Coordenação", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "agedoce-ger-apoio-cbhs"),
        new("agedoce-ger-administrativa", "AGEDOCE - Gerência Administrativa", "implementada", "implementada", "Gerência", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "super-agedoce"),
        new("agedoce-coord-administrativa", "AGEDOCE - Coordenação Administrativa", "implementada", "implementada", "Coordenação", "Unidade AGEDOCE.", "Estrutura regional AGEDOCE.", "agedoce-ger-administrativa"),
    ]);
}

public sealed record OrganogramaUnidade(string Id, string Title, string Type, string Status,
    string Role, string Description, string Summary, string? Parent);
