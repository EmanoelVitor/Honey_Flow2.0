using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace BackendApi.Messaging
{
    /// <summary>
    /// Publica eventos no exchange "honeyflow.events" (topic, durável).
    /// A conexão é aberta na primeira publicação e reaberta se cair.
    /// Quem consome (Email, Notificação, Auditoria) declara as próprias filas.
    /// </summary>
    public sealed class RabbitMqEventPublisher : IEventPublisher, IAsyncDisposable
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly RabbitMqSettings _cfg;
        private readonly ILogger<RabbitMqEventPublisher> _logger;
        private readonly SemaphoreSlim _lock = new(1, 1);

        private IConnection? _connection;
        private IChannel? _channel;

        public RabbitMqEventPublisher(IOptions<RabbitMqSettings> cfg, ILogger<RabbitMqEventPublisher> logger)
        {
            _cfg = cfg.Value;
            _logger = logger;
        }

        public async Task PublishAsync(string routingKey, object payload)
        {
            var body = JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType(), Json);

            await _lock.WaitAsync();
            try
            {
                var channel = await GetChannelAsync();

                var props = new BasicProperties
                {
                    Persistent = true,
                    ContentType = "application/json",
                    MessageId = Guid.NewGuid().ToString()
                };

                await channel.BasicPublishAsync(
                    exchange: _cfg.Exchange,
                    routingKey: routingKey,
                    mandatory: false,
                    basicProperties: props,
                    body: body);

                _logger.LogInformation("[RABBITMQ] Evento publicado: {RoutingKey}", routingKey);
            }
            finally
            {
                _lock.Release();
            }
        }

        private async Task<IChannel> GetChannelAsync()
        {
            if (_channel is { IsOpen: true })
                return _channel;

            if (_connection is not { IsOpen: true })
            {
                if (_channel != null) await _channel.DisposeAsync();
                if (_connection != null) await _connection.DisposeAsync();

                var factory = new ConnectionFactory
                {
                    HostName = _cfg.Host,
                    Port = _cfg.Port,
                    UserName = _cfg.User,
                    Password = _cfg.Password
                };
                _connection = await factory.CreateConnectionAsync();
            }

            _channel = await _connection.CreateChannelAsync();
            await _channel.ExchangeDeclareAsync(_cfg.Exchange, ExchangeType.Topic, durable: true);
            return _channel;
        }

        public async ValueTask DisposeAsync()
        {
            if (_channel != null) await _channel.DisposeAsync();
            if (_connection != null) await _connection.DisposeAsync();
            _lock.Dispose();
        }
    }
}
