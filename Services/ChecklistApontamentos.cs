using System.Text.Json;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public partial class ChecklistService
{
    private void AplicarApontamentos(Item origem, JsonElement payload, Checklist checklist)
    {
        if (origem.ApontamentoOrigemId.HasValue || origem.ApontamentoOrigem != null)
            throw new InvalidOperationException("Edite os apontamentos pela pergunta de origem.");

        var possuiLista = payload.TryGetProperty("apontamentos", out var lista);
        var filhos = checklist.Itens.Where(i => i.ApontamentoOrigemId == origem.Id && origem.Id != 0).ToList();
        if (origem.Analise != "nao_conforme")
        {
            foreach (var filho in filhos) { _db.Itens.Remove(filho); checklist.Itens.Remove(filho); }
            return;
        }
        if (!possuiLista) return; // Legacy clients and historical text remain supported.
        if (!origem.Pergunta.Contains("outros apontamentos", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Esta pergunta não permite apontamentos adicionais.");
        if (lista.ValueKind != JsonValueKind.Array || lista.GetArrayLength() > 100)
            throw new InvalidOperationException("Informe no máximo 100 apontamentos por pergunta.");

        var recebidos = lista.EnumerateArray().ToList();
        if (StatusExigeConclusao(checklist.Status) && recebidos.Count == 0)
            throw new InvalidOperationException("Descreva ao menos um apontamento e sua categoria.");
        var mantidos = new HashSet<int>();
        for (var indice = 0; indice < recebidos.Count; indice++)
        {
            var apontamento = recebidos[indice];
            var texto = GetStringOrNull(apontamento, "texto");
            var categoria = NormalizarCategoriaNaoConformidade(GetStringOrNull(apontamento, "categoria"));
            if (texto?.Length > 10000 || categoria?.Length > 100)
                throw new InvalidOperationException("Apontamento ou categoria excede o tamanho permitido.");
            if (StatusExigeConclusao(checklist.Status) && (texto == null || categoria == null))
                throw new InvalidOperationException("Cada apontamento exige descrição e categoria para concluir.");

            Item item;
            var id = TryGetId(apontamento, "id");
            if (indice == 0)
            {
                if (id > 0 && id != origem.Id) throw new InvalidOperationException("Apontamento de origem inválido.");
                item = origem;
            }
            else if (id > 0)
            {
                item = filhos.SingleOrDefault(i => i.Id == id)
                    ?? throw new InvalidOperationException("Apontamento não pertence a esta pergunta.");
                if (!mantidos.Add(item.Id)) throw new InvalidOperationException("Apontamento duplicado.");
            }
            else
            {
                item = new Item { Checklist = checklist, Elemento = origem.Elemento,
                    ElementoId = origem.ElementoId, ApontamentoOrigem = origem };
                _db.Itens.Add(item);
            }
            item.Analise = "nao_conforme";
            item.Categoria = categoria;
            item.Justificativa = texto;
            if (indice > 0) item.Pergunta = $"{origem.Pergunta.TrimEnd(':')} — Apontamento {indice + 1}";
        }
        foreach (var filho in filhos.Where(i => !mantidos.Contains(i.Id)))
        {
            _db.Itens.Remove(filho);
            checklist.Itens.Remove(filho);
        }
    }
}
