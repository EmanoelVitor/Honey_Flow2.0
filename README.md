# Honey Flow 🐝

O Honey Flow é um sistema de gerenciamento de apiários, colmeias e produção de mel. Ele permite que pequenos e médios apicultores monitorem seus apiários, controlem o estoque e acompanhem vendas e perdas.

Este repositório é o **projeto final de Sistemas Distribuídos**: o sistema original (monólito em .NET + React) foi mantido como **Core** e ganhou **5 microsserviços** ao redor, mais um **API Gateway**, comunicando-se por **REST, gRPC, RabbitMQ e WebSocket**.

Manual de uso: [clique aqui](https://drive.google.com/file/d/1XrOyurh2RvqMk1Qsp84di_o2amaehKIV/view?usp=sharing)

---

## Arquitetura

```
                         ┌──────────────────────────────┐
 Navegador (React) ──────▶  API Gateway (YARP) :8080    │
   REST + WebSocket      └──┬──────┬──────┬──────┬──────┘
                            │REST  │REST  │REST  │WebSocket
                            ▼      ▼      ▼      ▼
                         Core   Report  Clima  Notification
                      (BackendApi)│      │         ▲
                            ▲     │gRPC  │REST     │
                            └─────┘      ▼         │
                                     Open-Meteo    │
                                                   │
   Core ──RabbitMQ (exchange honeyflow.events)──┬──┘
                                                ├──▶ Email Service ──SMTP──▶ Mailtrap
                                                └──▶ Audit Service ──▶ banco próprio
```

| Serviço | Pasta | Responsabilidade | Comunicação |
|---|---|---|---|
| **API Gateway** | `ApiGateway/` | Entrada única do frontend; roteia, CORS, rate limit | REST + WebSocket (proxy YARP) |
| **Core** | `BackendApi/` | Regras de negócio: apiários, colmeias, movimentações, autenticação | REST, servidor gRPC, publica no RabbitMQ |
| **Report Service** | `ReportService/` | Relatórios em PDF/CSV de vendas, perdas e produção | gRPC → Core, REST ← frontend |
| **Notification Service** | `NotificationService/` | Alertas em tempo real (venda registrada, estoque baixo) | RabbitMQ → WebSocket |
| **Email Service** | `EmailService/` | E-mail de boas-vindas e recuperação de senha | RabbitMQ → SMTP |
| **Audit Service** | `AuditService/` | Histórico de tudo que acontece, com banco próprio | RabbitMQ, REST (consulta) |
| **Clima Service** | `ClimaService/` | Previsão do tempo e sugestão de período de colheita | REST externo (Open-Meteo) |
| **Frontend** | `Frontend/` | Interface React + Vite | REST/WebSocket via gateway |

### Tecnologias de comunicação

| De → Para | Tecnologia |
|---|---|
| Frontend → Gateway → Core / Report / Clima / Audit | HTTP/REST |
| Gateway → Notification → Frontend | WebSocket |
| Report → Core | **gRPC** (HTTP/2, contrato em `BackendApi/Protos/relatorio.proto`) |
| Core → Email / Audit / Notification | **RabbitMQ** (exchange topic `honeyflow.events`) |
| Clima → Open-Meteo | HTTP/REST externo |

Detalhes de eventos, portas e roteiro da demo: [`docs/INTEGRACAO.md`](docs/INTEGRACAO.md).

---

## Como rodar

**Pré-requisito:** Docker com Docker Compose.

```bash
git clone https://github.com/EmanoelVitor/Honey_Flow2.0.git
cd Honey_Flow2.0

cp .env.example .env
# Edite o .env e preencha JWT_KEY com um texto aleatório de 64+ caracteres.
# Para gerar:  openssl rand -hex 40

docker compose up -d --build
```

O primeiro build demora alguns minutos. Depois disso:

| O quê | Endereço |
|---|---|
| **Aplicação** | http://localhost:5173 |
| Status de todos os serviços | http://localhost:8080/gateway/status |
| Swagger do Core | http://localhost:8081/swagger |
| Painel do RabbitMQ | http://localhost:15673 (guest / guest) |

**Login padrão (administrador):** `admin@admin.com` / `admin`

> Se a porta 8080 já estiver em uso por outro projeto, pare-o antes (`docker ps` / `docker stop <nome>`).

### Variáveis do `.env`

| Variável | Obrigatória | Uso |
|---|---|---|
| `JWT_KEY` | sim | Chave do JWT, compartilhada por Core, Audit, Notification e Clima |
| `MAILTRAP_USER` / `MAILTRAP_PASS` | não | Credenciais do sandbox Mailtrap para o envio real de e-mails |
| `AUDIT_DB_PASSWORD` | não | Senha do banco da auditoria (padrão `HoneyAudit@123`) |

### Portas

| Serviço | Porta |
|---|---|
| Frontend | 5173 |
| **API Gateway** | **8080** |
| Core (REST / gRPC) | 8081 / 5001 |
| Audit Service | 8082 |
| Report Service | 8083 |
| Clima Service | 8084 |
| RabbitMQ (AMQP / painel) | 5673 / 15673 |
| SQL Server (Core / Auditoria) | 1433 / 1434 |

As portas dos serviços internos ficam expostas só para teste; o frontend fala apenas com o gateway.

### Parar

```bash
docker compose down        # para os containers
docker compose down -v     # também apaga o banco da auditoria
```

---

## Demonstração rápida

1. Entre com `admin@admin.com` / `admin` — o sino de notificações conecta via WebSocket.
2. Cadastre um apiário → notificação **"Apiário criado"**.
3. Registre uma colheita e uma venda → notificação **"Venda registrada"** (e **"Estoque baixo"** se ficar ≤ 5 kg).
4. Abra a **Auditoria** (ícone de prancheta) → os eventos aparecem no histórico.
5. Em **Relatório de Vendas**, clique em **PDF** ou **CSV** → Gateway → Report → gRPC → Core.
6. No dashboard, o card **Clima e Colheita** mostra a sugestão de período de colheita.
7. Em "Esqueceu a senha?", o e-mail de recuperação é enviado pelo Email Service (requer Mailtrap no `.env`).

---

## Tecnologias

- **Backend:** C# / .NET 9 (ASP.NET Core), Entity Framework Core 9, SQL Server
- **Gateway:** YARP (Yet Another Reverse Proxy)
- **Mensageria:** RabbitMQ (`RabbitMQ.Client`)
- **gRPC:** `Grpc.AspNetCore` / `Grpc.Net.Client` + Protocol Buffers
- **PDF:** QuestPDF
- **Autenticação:** JWT (validado em cada serviço)
- **Frontend:** React + Vite, React Router, Recharts, React Leaflet
- **Infra:** Docker e Docker Compose

---

## Organização do repositório

```
Honey_Flow2.0/
├── ApiGateway/            API Gateway (YARP)
├── BackendApi/            Core: API REST, servidor gRPC, publicação de eventos
├── ReportService/         Relatórios PDF/CSV (cliente gRPC)
├── NotificationService/   RabbitMQ → WebSocket
├── EmailService/          RabbitMQ → SMTP
├── AuditService/          RabbitMQ → banco de auditoria
├── ClimaService/          Clima e sugestão de colheita
├── Frontend/              React + Vite
├── docs/INTEGRACAO.md     Branches, portas, eventos e roteiro da demo
├── docker-compose.yml
└── .env.example
```

Cada serviço tem o próprio `README.md` com endpoints e configuração.
