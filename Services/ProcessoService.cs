using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using versaoCsharp.Data;
using versaoCsharp.Models;

namespace versaoCsharp.Services
{
    public class ProcessoService
    {
        private readonly AppDbContext _db;

        public ProcessoService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<Processo> CriarProcessoAsync(Dictionary<string, string?> dados)
        {
            ValidarNumeroSigad(dados.GetValueOrDefault("numero"));
            ValidarNumeroSiga(dados.GetValueOrDefault("numero_siga"));
            var areaNormalizada = AreaOrganogramaCatalog.NormalizarArea(dados.GetValueOrDefault("area"));

            var processo = new Processo
            {
                Entidade = string.IsNullOrWhiteSpace(dados.GetValueOrDefault("entidade")) ? null : ChecklistModelos.EntidadeValida(dados["entidade"]),
                Numero = dados.GetValueOrDefault("numero")?.Trim() ?? string.Empty,
                NumeroSiga = dados.GetValueOrDefault("numero_siga")?.Trim(),
                Objeto = dados.GetValueOrDefault("objeto") ?? string.Empty,
                DataAbertura = dados.GetValueOrDefault("data_abertura") ?? string.Empty,
                Modalidade = dados.GetValueOrDefault("modalidade") ?? string.Empty,
                Competencia = dados.GetValueOrDefault("competencia") ?? string.Empty,
                Area = areaNormalizada,
                Gestor = dados.GetValueOrDefault("gestor")
            };

            if (string.IsNullOrWhiteSpace(processo.Area) || !AreaOrganogramaCatalog.EhAreaOficial(processo.Area))
            {
                throw new InvalidOperationException("Informe uma área válida da lista oficial do organograma.");
            }

            if (!string.IsNullOrWhiteSpace(processo.Numero))
            {
                var existe = await _db.Processos.AnyAsync(p => p.Numero == processo.Numero);
                if (existe)
                {
                    throw new InvalidOperationException("Processo já cadastrado");
                }
            }

            _db.Processos.Add(processo);
            await _db.SaveChangesAsync();
            return processo;
        }

        public async Task<List<Processo>> ListarProcessosAsync()
        {
            return await _db.Processos
                .Include(p => p.Checklists)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Processo> BuscarPorIdAsync(int id)
        {
            var processo = await _db.Processos
                .Include(p => p.Checklists)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (processo == null)
                throw new InvalidOperationException("Processo não encontrado");

            return processo;
        }

        public async Task<Processo> AtualizarProcessoAsync(int id, Dictionary<string, string?> dados)
        {
            var processo = await _db.Processos
                .AsTracking()
                .FirstOrDefaultAsync(p => p.Id == id)
                ?? throw new InvalidOperationException("Processo não encontrado");

            if (dados.TryGetValue("numero", out var novoNumero) && !string.IsNullOrWhiteSpace(novoNumero))
            {
                novoNumero = novoNumero.Trim();
                dados["numero"] = novoNumero;
                if (novoNumero != processo.Numero) ValidarNumeroSigad(novoNumero);
                var duplicado = await _db.Processos.AnyAsync(p => p.Numero == novoNumero && p.Id != id);
                if (duplicado)
                {
                    throw new InvalidOperationException("Processo já cadastrado");
                }
            }

            void SetIfPresent(string key, Action<string?> setter)
            {
                if (dados.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                    setter(val);
            }

            if (dados.TryGetValue("numero_siga", out var siga) && siga != null)
            {
                ValidarNumeroSiga(siga);
                processo.NumeroSiga = string.IsNullOrWhiteSpace(siga) ? null : siga.Trim();
            }

            SetIfPresent("entidade", v => processo.Entidade = ChecklistModelos.EntidadeValida(v));
            SetIfPresent("numero", v => processo.Numero = v!);
            SetIfPresent("objeto", v => processo.Objeto = v!);
            SetIfPresent("data_abertura", v => processo.DataAbertura = v!);
            SetIfPresent("modalidade", v => processo.Modalidade = v!);
            SetIfPresent("competencia", v => processo.Competencia = v!);
            SetIfPresent("gestor", v => processo.Gestor = v);

            if (dados.GetValueOrDefault("area") != null)
            {
                var areaNormalizada = AreaOrganogramaCatalog.NormalizarArea(dados.GetValueOrDefault("area"));
                if (string.IsNullOrWhiteSpace(areaNormalizada) || !AreaOrganogramaCatalog.EhAreaOficial(areaNormalizada))
                {
                    throw new InvalidOperationException("Informe uma área válida da lista oficial do organograma.");
                }

                processo.Area = areaNormalizada;
            }

            await _db.SaveChangesAsync();
            return processo;
        }

        public static void ValidarNumeroSigad(string? numero)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(numero?.Trim() ?? "", @"^[0-9]{5}\.[0-9]{6}/[0-9]{4}$"))
                throw new InvalidOperationException("Informe o número SIGAD no formato 00000.000000/0000.");
        }

        private static void ValidarNumeroSiga(string? numero)
        {
            if (numero?.Trim().Length > 200)
                throw new InvalidOperationException("O número SIGA deve ter no máximo 200 caracteres.");
        }

        public async Task DeletarProcessoAsync(int id)
        {
            var processo = await _db.Processos
                .AsTracking()
                .Include(p => p.Checklists)
                .FirstOrDefaultAsync(p => p.Id == id)
                           ?? throw new InvalidOperationException("Processo não encontrado");
            if (processo.Checklists.Count > 0)
            {
                throw new InvalidOperationException("Não é possível excluir este processo porque ele possui checklist vinculado.");
            }

            _db.Processos.Remove(processo);
            await _db.SaveChangesAsync();
        }
    }
}
