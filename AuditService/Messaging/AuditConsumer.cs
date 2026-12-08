using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AuditService.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AuditService.Messaging;

/// <summary>Escuta TODOS os eventos do exchange (binding "#") e grava no banco de auditoria.</summary>
public class AuditConsumer : BackgroundService
{
    private const string RetryHeader = "x-retry-count";

    // Campos que nunca devem ir para o log de auditoria
    private static readonly HashSet<string> Sensitive = new(StringComparer.OrdinalIgnoreCase)
    {
        "resetLink", "token", "password", "newPassword", "senha", "passwordHash", "passwordSalt"
    };

    private readonly RabbitMqSettings _cfg;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AuditConsumer> _log;

    public AuditConsumer(IOptions<RabbitMqSettings> cfg, IServiceScopeFactory scopes, ILogger<AuditConsumer> log)
    {
        _cfg = cfg.Value;
        _scopes = scopes;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var factory = new ConnectionFactory
        {
            HostName = _cfg.Host,
            Port = _cfg.Port,
            UserName = _cfg.User,
            Password = _cfg.Password,
            AutomaticRecoveryEnabled = true
        };

        IConnection connection = await ConnectWithRetryAsync(factory, ct);
        await using var _ = connection;
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await DeclareTopologyAsync(channel, ct);
        await channel.BasicQosAsync(0, 1, false, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, ea) => HandleAsync(channel, ea, ct);

        await channel.BasicConsumeAsync(_cfg.Queue, autoAck: false, consumer, ct);
        _log.LogInformation("AuditService escutando a fila '{Queue}' (todos os eventos)", _cfg.Queue);

        await Task.Delay(Timeout.Infinite, ct).ContinueWith(_ => { });
    }

    private async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                return await factory.CreateConnectionAsync(ct);
            }
            catch (Exception ex)
            {
                _log.LogWarning("RabbitMQ indisponível ({Msg}). Nova tentativa em 5s...", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
        throw new OperationCanceledException(ct);
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(_cfg.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

        // Dead-letter própria da auditoria (separada da do e-mail)
        await channel.ExchangeDeclareAsync(_cfg.DeadLetterExchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(_cfg.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(_cfg.DeadLetterQueue, _cfg.DeadLetterExchange, "#", cancellationToken: ct);

        var args = new Dictionary<string, object?> { ["x-dead-letter-exchange"] = _cfg.DeadLetterExchange };
        await channel.QueueDeclareAsync(_cfg.Queue, durable: true, exclusive: false, autoDelete: false, arguments: args, cancellationToken: ct);

        // "#" = todos os eventos, de qualquer serviço
        await channel.QueueBindAsync(_cfg.Queue, _cfg.Exchange, "#", cancellationToken: ct);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken ct)
    {
        try
        {
            var body = Encoding.UTF8.GetString(ea.Body.ToArray());
            var log = BuildLog(ea.RoutingKey, body, ea.BasicProperties.MessageId);

            await SaveAsync(log, ct);
            await channel.BasicAckAsync(ea.DeliveryTag, false, ct);
        }
        catch (JsonException ex)
        {
            // Mensagem malformada: não adianta tentar de novo
            _log.LogError(ex, "JSON inválido (routing key {Key}). Enviando para dead-letter.", ea.RoutingKey);
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false, ct);
        }
        catch (Exception ex)
        {
            await HandleFailureAsync(channel, ea, ex, ct);
        }
    }

    private static AuditLog BuildLog(string routingKey, string body, string? messageId)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("O payload não é um objeto JSON.");

        Guid eventId;
        if (TryGetProp(root, "eventId", out var e) && e.ValueKind == JsonValueKind.String && e.TryGetGuid(out var g))
            eventId = g;
        else if (Guid.TryParse(messageId, out var m))
            eventId = m;
        else
            eventId = Guid.NewGuid();

        int? userId = null;
        if (TryGetProp(root, "userId", out var u) && u.ValueKind == JsonValueKind.Number && u.TryGetInt32(out var uid))
            userId = uid;

        var now = DateTime.UtcNow;
        var ocorridoEm = now;
        if (TryGetProp(root, "occurredAt", out var o) && o.ValueKind == JsonValueKind.String && o.TryGetDateTime(out var dt))
            ocorridoEm = dt.ToUniversalTime();

        // Remove dados sensíveis antes de guardar
        var node = JsonNode.Parse(body)!;
        Redact(node);

        return new AuditLog
        {
            EventId = eventId,
            RoutingKey = routingKey,
            UserId = userId,
            Payload = node.ToJsonString(),
            OcorridoEm = ocorridoEm,
            RecebidoEm = now
        };
    }

    private static bool TryGetProp(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static void Redact(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    if (Sensitive.Contains(key))
                        obj[key] = JsonValue.Create("***");
                    else
                        Redact(obj[key]);
                }
                break;
            case JsonArray arr:
                foreach (var item in arr) Redact(item);
                break;
        }
    }

    private async Task SaveAsync(AuditLog log, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuditDbContext>();

        // Idempotência: o mesmo evento nunca é gravado duas vezes
        if (await db.AuditLogs.AnyAsync(x => x.EventId == log.EventId, ct))
        {
            _log.LogInformation("Evento {EventId} já registrado. Ignorando duplicata.", log.EventId);
            return;
        }

        db.AuditLogs.Add(log);
        try
        {
            await db.SaveChangesAsync(ct);
            _log.LogInformation("Auditoria: {Key} (evento {EventId}) registrado.", log.RoutingKey, log.EventId);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _log.LogInformation("Evento {EventId} já registrado (corrida). Ignorando.", log.EventId);
        }
    }

    private async Task HandleFailureAsync(IChannel channel, BasicDeliverEventArgs ea, Exception ex, CancellationToken ct)
    {
        int retries = 0;
        if (ea.BasicProperties.Headers != null &&
            ea.BasicProperties.Headers.TryGetValue(RetryHeader, out var raw) && raw is int n)
            retries = n;

        if (retries >= _cfg.MaxRetries)
        {
            _log.LogError(ex, "Falhou {N} vezes. Enviando para dead-letter.", retries);
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false, ct);
            return;
        }

        _log.LogWarning("Falha ao gravar auditoria (tentativa {N}/{Max}): {Msg}", retries + 1, _cfg.MaxRetries, ex.Message);
        await Task.Delay(TimeSpan.FromSeconds(_cfg.RetryDelaySeconds), ct);

        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = ea.BasicProperties.MessageId,
            Headers = new Dictionary<string, object?> { [RetryHeader] = retries + 1 }
        };
        // Republica direto na fila de auditoria (exchange padrão), sem afetar os outros consumidores
        await channel.BasicPublishAsync(exchange: "", routingKey: _cfg.Queue, mandatory: false, basicProperties: props, body: ea.Body, cancellationToken: ct);
        await channel.BasicAckAsync(ea.DeliveryTag, false, ct);
    }
}
