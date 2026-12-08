namespace AuditService.Data;

/// <summary>Registro imutável: quem fez o quê e quando.</summary>
public class AuditLog
{
    public long Id { get; set; }

    /// <summary>Id do evento (vem do publicador). Único: impede registro duplicado.</summary>
    public Guid EventId { get; set; }

    /// <summary>Routing key do evento, ex.: "user.created", "venda.registrada".</summary>
    public string RoutingKey { get; set; } = "";

    /// <summary>Quem fez a ação (quando o evento informa userId).</summary>
    public int? UserId { get; set; }

    /// <summary>Corpo do evento em JSON, já sem dados sensíveis (links, tokens, senhas).</summary>
    public string Payload { get; set; } = "{}";

    /// <summary>Quando a ação aconteceu (occurredAt do evento; se ausente, a hora do recebimento). UTC.</summary>
    public DateTime OcorridoEm { get; set; }

    /// <summary>Quando o AuditService gravou. UTC.</summary>
    public DateTime RecebidoEm { get; set; }
}
