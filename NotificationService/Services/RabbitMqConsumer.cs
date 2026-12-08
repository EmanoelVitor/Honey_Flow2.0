using System.Text;
using System.Text.Json;
using NotificationService.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NotificationService.Services;

/// <summary>
/// Consome os eventos do Core no RabbitMQ (exchange topic) e repassa
/// a notificação ao usuário certo via WebSocket.
/// </summary>
public class RabbitMqConsumer : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IConfiguration _config;
    private readonly ConnectionManager _connections;
    private readonly ILogger<RabbitMqConsumer> _logger;

    public RabbitMqConsumer(IConfiguration config, ConnectionManager connections, ILogger<RabbitMqConsumer> logger)
    {
        _config = config;
        _connections = connections;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // O RabbitMQ demora a subir no Docker: tenta de novo até conseguir.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "RabbitMQ indisponível. Nova tentativa em 5s...");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken ct)
    {
        var section = _config.GetSection("RabbitMq");
        var exchange = section["Exchange"] ?? "honeyflow.events";
        var queue = section["Queue"] ?? "notification.queue";
        var keys = section.GetSection("RoutingKeys").Get<string[]>() ?? ["#"];

        var factory = new ConnectionFactory
        {
            HostName = section["Host"] ?? "localhost",
            Port = int.TryParse(section["Port"], out var p) ? p : 5672,
            UserName = section["User"] ?? "guest",
            Password = section["Password"] ?? "guest",
            AutomaticRecoveryEnabled = true
        };

        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        foreach (var key in keys)
            await channel.QueueBindAsync(queue, exchange, key, cancellationToken: ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var body = Encoding.UTF8.GetString(ea.Body.ToArray());
                var evt = JsonSerializer.Deserialize<DomainEvent>(body, Json);

                if (evt is null || evt.UserId <= 0)
                {
                    _logger.LogWarning("Evento inválido descartado: {Body}", body);
                }
                else if (NotificationFactory.FromEvent(evt) is { } notification)
                {
                    _logger.LogInformation("Evento {Event} -> usuário {UserId}", evt.EventType, evt.UserId);
                    await _connections.SendToUserAsync(evt.UserId, notification, ct);
                }

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro processando mensagem; descartando.");
                // requeue:false evita loop infinito com mensagem "envenenada"
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, ct);
            }
        };

        await channel.BasicConsumeAsync(queue, autoAck: false, consumer, ct);
        _logger.LogInformation("Consumindo '{Queue}' (exchange '{Exchange}', chaves: {Keys})",
            queue, exchange, string.Join(", ", keys));

        // Mantém a conexão viva até o serviço parar ou a conexão cair.
        var closed = new TaskCompletionSource();
        connection.ConnectionShutdownAsync += (_, _) => { closed.TrySetResult(); return Task.CompletedTask; };
        using var reg = ct.Register(() => closed.TrySetResult());
        await closed.Task;
    }
}
