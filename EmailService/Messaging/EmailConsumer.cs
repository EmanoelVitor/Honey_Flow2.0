using System.Text;
using System.Text.Json;
using EmailService.Events;
using EmailService.Smtp;
using EmailService.Templates;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace EmailService.Messaging;

public class EmailConsumer : BackgroundService
{
    private const string RoutingUserCreated = "user.created";
    private const string RoutingPasswordReset = "user.password_reset_requested";
    private const string RetryHeader = "x-retry-count";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly RabbitMqSettings _cfg;
    private readonly ISmtpSender _smtp;
    private readonly ILogger<EmailConsumer> _log;

    public EmailConsumer(IOptions<RabbitMqSettings> cfg, ISmtpSender smtp, ILogger<EmailConsumer> log)
    {
        _cfg = cfg.Value;
        _smtp = smtp;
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

        // O RabbitMQ pode demorar a subir no Docker: tenta conectar até conseguir.
        IConnection connection = await ConnectWithRetryAsync(factory, ct);
        await using var _ = connection;
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await DeclareTopologyAsync(channel, ct);

        // Processa uma mensagem por vez
        await channel.BasicQosAsync(0, 1, false, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, ea) => HandleAsync(channel, ea, ct);

        await channel.BasicConsumeAsync(_cfg.Queue, autoAck: false, consumer, ct);
        _log.LogInformation("EmailService escutando a fila '{Queue}'", _cfg.Queue);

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
        // Exchange principal (o Core publica aqui)
        await channel.ExchangeDeclareAsync(_cfg.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

        // Dead-letter: mensagens que falharam de vez vão para cá
        await channel.ExchangeDeclareAsync(_cfg.DeadLetterExchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(_cfg.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(_cfg.DeadLetterQueue, _cfg.DeadLetterExchange, "#", cancellationToken: ct);

        // Fila do e-mail, ligada só aos eventos que interessam
        var args = new Dictionary<string, object?> { ["x-dead-letter-exchange"] = _cfg.DeadLetterExchange };
        await channel.QueueDeclareAsync(_cfg.Queue, durable: true, exclusive: false, autoDelete: false, arguments: args, cancellationToken: ct);
        await channel.QueueBindAsync(_cfg.Queue, _cfg.Exchange, RoutingUserCreated, cancellationToken: ct);
        await channel.QueueBindAsync(_cfg.Queue, _cfg.Exchange, RoutingPasswordReset, cancellationToken: ct);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetString(ea.Body.ToArray());

        try
        {
            switch (ea.RoutingKey)
            {
                case RoutingUserCreated:
                {
                    var evt = JsonSerializer.Deserialize<UserCreatedEvent>(body, Json)
                              ?? throw new InvalidDataException("Payload inválido");
                    var (subject, html) = EmailTemplates.Welcome(evt);
                    await _smtp.SendAsync(evt.Email, subject, html, ct);
                    _log.LogInformation("Boas-vindas enviado para {Email}", evt.Email);
                    break;
                }
                case RoutingPasswordReset:
                {
                    var evt = JsonSerializer.Deserialize<PasswordResetRequestedEvent>(body, Json)
                              ?? throw new InvalidDataException("Payload inválido");
                    var (subject, html) = EmailTemplates.PasswordReset(evt);
                    await _smtp.SendAsync(evt.Email, subject, html, ct);
                    _log.LogInformation("Reset de senha enviado para {Email}", evt.Email);
                    break;
                }
                default:
                    _log.LogWarning("Routing key desconhecida: {Key}", ea.RoutingKey);
                    break;
            }

            await channel.BasicAckAsync(ea.DeliveryTag, false, ct);
        }
        catch (JsonException ex)
        {
            // Mensagem malformada: não adianta tentar de novo, vai direto pra dead-letter.
            _log.LogError(ex, "JSON inválido. Enviando para dead-letter.");
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false, ct);
        }
        catch (Exception ex)
        {
            await HandleFailureAsync(channel, ea, ex, ct);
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

        _log.LogWarning("Falha ao enviar e-mail (tentativa {N}/{Max}): {Msg}", retries + 1, _cfg.MaxRetries, ex.Message);
        await Task.Delay(TimeSpan.FromSeconds(_cfg.RetryDelaySeconds), ct);

        // Republica a mesma mensagem com o contador +1 e confirma a original.
        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = new Dictionary<string, object?> { [RetryHeader] = retries + 1 }
        };
        await channel.BasicPublishAsync(_cfg.Exchange, ea.RoutingKey, mandatory: false, basicProperties: props, body: ea.Body, cancellationToken: ct);
        await channel.BasicAckAsync(ea.DeliveryTag, false, ct);
    }
}
