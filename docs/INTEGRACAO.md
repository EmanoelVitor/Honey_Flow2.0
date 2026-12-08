# Integração dos microsserviços (branch `develop`)

## Organização das branches

```
main                                  versão original (monólito)
├── feat/pessoa-3-email-service       Pessoa 3 — Email + Audit + recuperação de senha + RabbitMQ no Core
├── feature/notification-service      Pessoa 2 — Notification (RabbitMQ -> WebSocket) + sino no front
├── feature/clima-service             Pessoa 5 — Clima (Open-Meteo) + card de colheita
├── feature/core-grpc                 Pessoa 4 — servidor gRPC no Core (base do Report)
├── feature/report-service            Pessoa 4 — Report Service (PDF/CSV) + botões de exportar
├── feature/api-gateway               Pessoa 4 — API Gateway (YARP)
├── feature/core-eventos-dominio      eventos de venda/estoque/apiário no Core (proposta para a Pessoa 1)
└── develop                           junção de TODAS as branches acima, pronta para o compose
```

Regra: cada um trabalha na sua `feature/*`; a `develop` só recebe *merge*. Quando a demo estiver ok, `develop` -> `main`.

## Portas

| Serviço | Porta no host | Quem acessa |
|---|---|---|
| **gateway** | **8080** | o frontend (único ponto de entrada) |
| frontend | 5173 | navegador |
| api (Core) | 8081 (REST) / 5001 (gRPC) | gateway / report-service (porta 8081 só para Swagger) |
| audit-service | 8082 | gateway (porta só para teste) |
| report-service | 8083 | gateway (porta só para teste) |
| clima-service | 8084 | gateway (porta só para teste) |
| notification-service | — | gateway (`/ws/notifications`) |
| email-service | — | só consome o RabbitMQ |
| rabbitmq | 5673 (AMQP) / 15673 (painel) | Core e consumidores |
| sqlserver / audit-db | 1433 / 1434 | Core / Audit |

## Tecnologias de comunicação (setas do diagrama)

| De | Para | Tecnologia |
|---|---|---|
| Frontend | Gateway | HTTP/REST |
| Frontend | Gateway → Notification | WebSocket |
| Gateway | Core, Report, Clima, Audit | HTTP/REST (proxy reverso YARP) |
| Report | Core | **gRPC** (HTTP/2, contrato `relatorio.proto`) |
| Core | Email, Audit, Notification | **RabbitMQ** (exchange topic `honeyflow.events`) |
| Clima | Open-Meteo | HTTP/REST externo |

## Eventos no RabbitMQ (exchange `honeyflow.events`)

| Routing key | Publicado quando | Consumido por |
|---|---|---|
| `user.created` | cadastro de usuário | Email (boas-vindas), Audit |
| `user.password_reset_requested` | "esqueci minha senha" | Email, Audit |
| `venda.registrada` | movimentação do tipo venda | Notification, Audit |
| `colheita.registrada` / `perda.registrada` / `doacao.registrada` | demais movimentações | Audit |
| `estoque.baixo` | estoque ≤ `Alertas:EstoqueBaixoKg` (5 kg) após saída | Notification, Audit |
| `apiario.criado` | cadastro de apiário | Notification, Audit |

## Como subir

```bash
git checkout develop
cp .env.example .env        # preencha JWT_KEY (64+ caracteres) e, se quiser e-mail real, o Mailtrap
docker compose up -d --build
curl http://localhost:8080/gateway/status    # todos os serviços devem aparecer "ok"
```

## Roteiro da demo

1. Abrir `http://localhost:5173`, fazer login (sino de notificações conectado).
2. Registrar uma **venda** → toast/sino com "Venda registrada" (RabbitMQ → Notification → WebSocket).
3. Mostrar o **log de auditoria** (tela Auditoria, usuário admin) com o evento `venda.registrada`.
4. "Esqueci minha senha" → e-mail na caixa do Mailtrap (RabbitMQ → Email).
5. Relatório de Vendas → **PDF** e **CSV** (Front → Gateway → Report → gRPC → Core).
6. Dashboard → card de **sugestão de colheita** (Gateway → Clima → Open-Meteo).
7. `http://localhost:8080/gateway/status` e painel do RabbitMQ (`http://localhost:15673`, guest/guest).
