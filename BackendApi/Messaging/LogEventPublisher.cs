using System.Text.Json;

namespace BackendApi.Messaging
{
    /// <summary>
    /// Implementação PROVISÓRIA: só escreve o evento no log.
    /// Substituída pela implementação com RabbitMQ quando a Pessoa 1 entregar.
    /// </summary>
    public class LogEventPublisher : IEventPublisher
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly ILogger<LogEventPublisher> _logger;

        public LogEventPublisher(ILogger<LogEventPublisher> logger) => _logger = logger;

        public Task PublishAsync(string routingKey, object payload)
        {
            _logger.LogInformation("[EVENTO] {RoutingKey}: {Payload}", routingKey, JsonSerializer.Serialize(payload, Json));
            return Task.CompletedTask;
        }
    }
}
