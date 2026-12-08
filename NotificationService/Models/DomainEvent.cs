namespace NotificationService.Models;

/// <summary>
/// Envelope publicado pelo Core no RabbitMQ (routing key == EventType).
/// Exemplo:
/// { "eventType":"venda.registrada", "userId":1, "occurredAt":"2026-12-01T12:00:00Z",
///   "data": { "apiarioId":3, "quantidadeKg":12.5, "valor":250.0 } }
/// </summary>
public class DomainEvent
{
    public string EventType { get; set; } = string.Empty;
    public int UserId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, System.Text.Json.JsonElement> Data { get; set; } = new();
}

/// <summary>Mensagem enviada ao navegador pelo WebSocket.</summary>
public record NotificationMessage(
    string Id,
    string EventType,
    string Type,      // success | info | warning | error (mesmos tipos do Toast do front)
    string Title,
    string Message,
    DateTime OccurredAt);
