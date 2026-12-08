using System.Globalization;
using System.Text.Json;
using NotificationService.Models;

namespace NotificationService.Services;

/// <summary>Traduz um evento de domínio em uma notificação legível para o apicultor.</summary>
public static class NotificationFactory
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static NotificationMessage? FromEvent(DomainEvent e)
    {
        (string Type, string Title, string Message)? r = e.EventType switch
        {
            "venda.registrada" => (
                "success",
                "Venda registrada",
                $"Venda de {Kg(e, "quantidadeKg")} kg" +
                (Num(e, "valor") is decimal v ? $" por {v.ToString("C", PtBr)}" : "") +
                (Id(e, "apiarioId") is { } a ? $" no apiário #{a}." : ".")),

            "apiario.criado" => (
                "info",
                "Apiário criado",
                Id(e, "apiarioId") is { } a ? $"O apiário #{a} foi cadastrado com sucesso." : "Novo apiário cadastrado."),

            "estoque.baixo" => (
                "warning",
                "Estoque baixo",
                $"O estoque de mel está em {Kg(e, "estoqueKg")} kg" +
                (Id(e, "apiarioId") is { } a ? $" no apiário #{a}." : ".")),

            "usuario.criado" => (
                "success",
                "Bem-vindo ao Honey Flow!",
                "Sua conta foi criada. Comece cadastrando seu primeiro apiário."),

            _ => null
        };

        if (r is null) return null; // evento que este serviço não notifica

        return new NotificationMessage(
            Guid.NewGuid().ToString("N"), e.EventType, r.Value.Type, r.Value.Title, r.Value.Message, e.OccurredAt);
    }

    private static string Kg(DomainEvent e, string key) =>
        (Num(e, key) ?? 0).ToString("0.##", PtBr);

    // Chaves do "data" são buscadas sem diferenciar maiúsculas/minúsculas.
    private static bool TryGet(DomainEvent e, string key, out JsonElement el)
    {
        foreach (var (k, v) in e.Data)
        {
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) { el = v; return true; }
        }
        el = default;
        return false;
    }

    private static decimal? Num(DomainEvent e, string key) =>
        TryGet(e, key, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)
            ? d : null;

    private static string? Id(DomainEvent e, string key)
    {
        if (!TryGet(e, key, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.Number => el.GetRawText(),
            JsonValueKind.String => el.GetString(),
            _ => null
        };
    }
}
