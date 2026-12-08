namespace EmailService.Messaging;

public class RabbitMqSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string User { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string Exchange { get; set; } = "honeyflow.events";
    public string Queue { get; set; } = "email.queue";
    public string DeadLetterExchange { get; set; } = "honeyflow.events.dlx";
    public string DeadLetterQueue { get; set; } = "email.dead-letter";
    public int MaxRetries { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 5;
}
