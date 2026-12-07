using System.Net;
using EmailService.Events;

namespace EmailService.Templates;

public static class EmailTemplates
{
    public static (string Subject, string Html) Welcome(UserCreatedEvent e)
    {
        var nome = WebUtility.HtmlEncode(e.Nome);
        var body = $"""
            <h2 style="margin:0 0 12px">Bem-vindo(a), {nome}! 🐝</h2>
            <p>Sua conta no <strong>HoneyFlow</strong> foi criada com sucesso.</p>
            <p>Agora você já pode cadastrar seus apiários, colmeias e acompanhar a produção de mel.</p>
            """;
        return ("Bem-vindo ao HoneyFlow", Layout(body));
    }

    public static (string Subject, string Html) PasswordReset(PasswordResetRequestedEvent e)
    {
        var nome = WebUtility.HtmlEncode(e.Nome);
        var link = WebUtility.HtmlEncode(e.ResetLink);
        var expira = e.ExpiresAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        var body = $"""
            <h2 style="margin:0 0 12px">Recuperação de senha</h2>
            <p>Olá, {nome}. Recebemos um pedido para redefinir a senha da sua conta.</p>
            <p style="margin:24px 0">
              <a href="{link}" style="background:#f59e0b;color:#fff;padding:12px 24px;border-radius:6px;text-decoration:none;font-weight:bold">
                Redefinir senha
              </a>
            </p>
            <p style="font-size:13px;color:#666">O link expira em {expira}. Se você não pediu isso, ignore este e-mail.</p>
            """;
        return ("Redefinição de senha - HoneyFlow", Layout(body));
    }

    private static string Layout(string content) => $"""
        <div style="font-family:Arial,sans-serif;background:#fff8e6;padding:24px">
          <div style="max-width:520px;margin:auto;background:#fff;border-radius:8px;padding:24px;color:#333">
            {content}
            <hr style="border:none;border-top:1px solid #eee;margin:24px 0">
            <p style="font-size:12px;color:#999">HoneyFlow - gestão de apiários</p>
          </div>
        </div>
        """;
}
