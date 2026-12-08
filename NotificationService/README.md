# Notification Service

Microsserviço do Honey Flow que avisa o apicultor **em tempo real** (sem recarregar a página).

```
Core ──AMQP──▶ RabbitMQ ──AMQP──▶ Notification ──WebSocket──▶ Gateway ──▶ Frontend
```

| Entrada | Saída |
|---|---|
| RabbitMQ (exchange `honeyflow.events`, fila `notification.queue`) | WebSocket `GET /ws/notifications?access_token=<JWT>` |

## Contrato do evento (o Core precisa publicar assim)

Exchange **topic** `honeyflow.events` (durável). A *routing key* é igual ao `eventType`. Corpo em JSON (camelCase):

```json
{
  "eventType": "venda.registrada",
  "userId": 1,
  "occurredAt": "2026-12-01T12:00:00Z",
  "data": { "apiarioId": 3, "quantidadeKg": 12.5, "valor": 250.0 }
}
```

| routing key | `data` | Notificação |
|---|---|---|
| `venda.registrada` | `apiarioId`, `quantidadeKg`, `valor` | sucesso |
| `apiario.criado` | `apiarioId` | info |
| `estoque.baixo` | `apiarioId`, `estoqueKg` | aviso |
| `usuario.criado` | – | boas-vindas |

`userId` é o dono do apiário (mesmo valor da claim `NameIdentifier` do JWT): só as conexões desse usuário recebem a mensagem.
`senha.recuperacao` não passa por aqui, é do Email Service.

## WebSocket

- Autenticação: o serviço valida o JWT do Core (mesma chave, `AppSettings__Token`). O token vai na query string porque o navegador não envia header em WebSocket.
- Mensagem enviada ao navegador:
  `{ "id", "eventType", "type": "success|info|warning|error", "title", "message", "occurredAt" }`
- Se o usuário estiver offline, a notificação é descartada (não há histórico).

## Para o Gateway (YARP)

A rota `/ws/notifications` deve apontar para `http://notification:80`. O YARP já repassa o upgrade de WebSocket.
Não exija autorização nessa rota no gateway: o próprio serviço valida o token.

```json
"notification-ws": {
  "ClusterId": "notification",
  "Match": { "Path": "/ws/{**catch-all}" }
}
...
"notification": { "Destinations": { "d1": { "Address": "http://notification:80/" } } }
```

## Testar sem o Core

```bash
docker compose up -d rabbitmq notification
python3 scripts/publish-test-event.py 1 venda   # 1 = id do usuário logado
```

Painel do RabbitMQ: http://localhost:15672 (guest/guest). Health do serviço: `GET /health`.
