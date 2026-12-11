using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;
using versaoCsharp.Models;

namespace ControleInterno.Tests;

public sealed class DatabaseFixture : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    public AppDbContext Db { get; }

    public DatabaseFixture()
    {
        connection.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
        Db.Database.EnsureCreated();
    }

    public async Task<Checklist> ChecklistAsync(bool completo = false, DateTime? data = null, string modalidade = "dispensa")
    {
        var processo = new Processo { Numero = Guid.NewGuid().ToString("N")[..20], Modalidade = modalidade };
        var checklist = new Checklist { Processo = processo, Modalidade = modalidade, DataCriacao = data ?? new DateTime(2026, 12, 9), Competencia = "Antiga" };
        var elemento = new Elemento { Checklist = checklist, ElementoNome = "Documento", DataElemento = data ?? new DateTime(2026, 12, 9), Nup = "123" };
        Db.Itens.Add(new Item { Checklist = checklist, Elemento = elemento, Pergunta = "Documento válido?", Analise = completo ? "conforme" : null });
        Db.CronoAnalises.Add(new CronoAnalise { Checklist = checklist, Fase = "Análise", DataInicio = new DateTime(2026, 12, 8), DataFim = new DateTime(2026, 12, 9), Duracao = 1 });
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        return checklist;
    }

    public void Dispose() { Db.Dispose(); connection.Dispose(); }
}
