using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public static class CadastroProcessoAtualizacao
{
    public const string PerguntaAntiga = "3.1 A autoridade competente designou o agente responsável pela contratação e o gestor substituto?";
    public const string PerguntaCorreta = "3.1 A autoridade competente designou o gestor do processo e o gestor substituto?";

    public static async Task AplicarAsync(AppDbContext db)
    {
        // Preserve employee records already maintained in the local organogram.
        var pessoas = new[]
        {
            ("Adriano Ferreira Batista", "adriano.batista@agedoce.org.br", "tecnica", "Técnica"),
            ("Juliana Vilela Pinto", "juliana.vilela@agedoce.org.br", "apoio-cbhs", "de Apoio aos CBHs"),
            ("Miquéias Calebe Donde", "miqueias.donde@agedoce.org.br", "administrativa", "Administrativa")
        };
        foreach (var (nome, email, slug, area) in pessoas)
        {
            if (await db.OrganogramaFuncionarios.AnyAsync(f => f.Email.ToLower() == email || f.Nome.ToLower() == nome.ToLower()))
                continue;
            db.OrganogramaFuncionarios.Add(new OrganogramaFuncionario
            {
                Nome = nome, Email = email, UnidadeId = "agedoce-ger-" + slug,
                UnidadeNome = "AGEDOCE - Gerência " + area, Cargo = "Gerente", Local = "AGEDOCE",
                CriadoEm = DateTime.UtcNow
            });
        }

        // Correct only the known template wording; keep all answers and custom questions.
        var itens = await db.Itens.AsTracking()
            .Where(i => i.Checklist != null && i.Checklist.Tipo == "ato-convocatorio-p1" && i.Pergunta == PerguntaAntiga)
            .ToListAsync();
        foreach (var item in itens) item.Pergunta = PerguntaCorreta;
        await db.SaveChangesAsync();
    }
}
