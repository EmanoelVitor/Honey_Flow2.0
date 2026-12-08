# AuditService

Guarda o histórico de tudo que acontece no sistema: **quem fez o quê e quando**.

- **Entrada:** RabbitMQ (AMQP). Fila `audit.queue` ligada a `#` no exchange `honeyflow.events` (recebe todos os eventos).
- **Saída:** REST `GET /api/auditoria` (somente Admin, JWT do Core).
- **Banco próprio:** SQL Server separado do Core, tabela `AuditLogs`.
- **Append-only:** só inclui registros. O `DbContext` recusa alterações e exclusões.
- **Sem duplicatas:** `EventId` é único; reentrega do mesmo evento é ignorada.
- **Dados sensíveis:** `resetLink`, `token`, `password` etc. são trocados por `***` antes de gravar.
- **Falhas:** retry (3x) e dead-letter `audit.dead-letter`.

## Consulta
`GET /api/auditoria?userId=2&tipo=user&de=2026-12-01&ate=2026-12-07&page=1&pageSize=20`

| Filtro | Significado |
|---|---|
| `userId` | quem fez a ação |
| `tipo` | routing key exata (`user.created`) ou prefixo (`user` = `user.*`) |
| `de`, `ate` | período (`ate` sem hora inclui o dia inteiro) |
| `page`, `pageSize` | paginação (máx. 100) |

Exige header `Authorization: Bearer <token>` de um usuário Admin.
