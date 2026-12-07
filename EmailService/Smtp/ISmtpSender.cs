namespace EmailService.Smtp;

public interface ISmtpSender
{
    Task SendAsync(string to, string subject, string html, CancellationToken ct = default);
}
