namespace BackendApi.Messaging
{
    /// <summary>
    /// Envelope dos eventos de domínio publicados no exchange "honeyflow.events".
    /// Routing key == EventType. Formato esperado pelo NotificationService e pelo AuditService:
    /// { "eventId", "eventType", "userId", "occurredAt", "data": { ... } }
    /// </summary>
    public record DomainEvent(
        Guid EventId,
        string EventType,
        int UserId,
        DateTime OccurredAt,
        object Data)
    {
        public static DomainEvent Criar(string eventType, int userId, object data) =>
            new(Guid.NewGuid(), eventType, userId, DateTime.UtcNow, data);
    }

    public static class EventPublisherExtensions
    {
        /// <summary>
        /// Publica o evento sem derrubar a operação principal se o RabbitMQ estiver fora:
        /// a venda/apiário já foi salvo no banco, o evento é "efeito colateral".
        /// </summary>
        public static async Task PublicarSemFalharAsync(this IEventPublisher publisher, DomainEvent evento, ILogger logger)
        {
            try
            {
                await publisher.PublishAsync(evento.EventType, evento);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Falha ao publicar {EventType} (user {UserId})", evento.EventType, evento.UserId);
            }
        }
    }
}
