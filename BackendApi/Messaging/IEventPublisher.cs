namespace BackendApi.Messaging
{
    /// <summary>
    /// Contrato para publicar eventos. A implementação real (RabbitMQ) é da Pessoa 1.
    /// routingKey: ex. "user.created", "user.password_reset_requested"
    /// O payload deve ser serializado em camelCase (JsonSerializerDefaults.Web).
    /// </summary>
    public interface IEventPublisher
    {
        Task PublishAsync(string routingKey, object payload);
    }
}
