namespace EmailService.Smtp;

public class SmtpSettings
{
    public string Host { get; set; } = "sandbox.smtp.mailtrap.io";
    public int Port { get; set; } = 2525;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "no-reply@honeyflow.com";
    public string FromName { get; set; } = "HoneyFlow";
}
