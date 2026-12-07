# EmailService

Worker .NET 9 que consome eventos do RabbitMQ e envia e-mails por SMTP (Mailtrap).

| Routing key | Ação |
|---|---|
| `user.created` | e-mail de boas-vindas |
| `user.password_reset_requested` | e-mail com link de redefinição |

Exchange: `honeyflow.events` (topic) · Fila: `email.queue` · DLQ: `email.dead-letter`

## Rodar local
1. `docker run -d -p 5672:5672 -p 15672:15672 rabbitmq:3-management`
2. Preencha `Smtp:User` e `Smtp:Password` (appsettings.Development.json ou variáveis de ambiente).
3. `dotnet run`

## Testar sem o Core
Painel `http://localhost:15672` (guest/guest) → Exchanges → `honeyflow.events` → Publish message.

Routing key `user.password_reset_requested`, payload:
```json
{"eventId":"3f2b8c7e-1111-4a2b-9c1d-000000000001","userId":1,"nome":"Maria","email":"maria@teste.com","resetLink":"http://localhost:5173/reset-password?token=abc123","expiresAt":"2026-12-31T23:59:00Z"}
```

Routing key `user.created`:
```json
{"eventId":"3f2b8c7e-1111-4a2b-9c1d-000000000002","userId":1,"nome":"Maria","email":"maria@teste.com","occurredAt":"2026-12-07T10:00:00Z"}
```
O e-mail deve aparecer na inbox do Mailtrap.

## Testar a dead-letter
Publique um payload inválido (ex.: `{`): vai direto para `email.dead-letter`.
Para testar retry, deixe o `Smtp:Password` errado: 3 tentativas e depois DLQ.
