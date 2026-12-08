# API Gateway (YARP)

Ponto **único de entrada** do Honey Flow. O frontend só conhece `http://localhost:8080`;
o gateway decide para qual microsserviço cada requisição vai.

Feito com [YARP](https://github.com/microsoft/reverse-proxy) (Yet Another Reverse Proxy, da Microsoft), em .NET 9.

## Rotas

| Caminho | Serviço de destino | Protocolo |
|---|---|---|
| `/api/relatorios/**` | Report Service (`report-service:80`) | HTTP/REST |
| `/api/clima/**` | Clima Service (`clima-service:80`) | HTTP/REST |
| `/api/auditoria/**` | Audit Service (`audit-service:80`) | HTTP/REST |
| `/ws/**` | Notification Service (`notification-service:80`) | WebSocket |
| `/swagger/**` | Core (`api:80`) | HTTP |
| `/api/**` (o resto) | Core / BackendApi (`api:80`) | HTTP/REST |

As rotas mais específicas têm `Order` menor, então `/api/relatorios` nunca cai no Core.
O Email Service não aparece aqui porque não tem HTTP: ele só consome o RabbitMQ.

## O que o gateway faz

- **Roteamento por caminho** (configurado no `appsettings.json`, seção `ReverseProxy`).
- **WebSocket**: o YARP faz o *upgrade* e mantém o túnel com o Notification Service.
- **CORS centralizado**: só o gateway responde CORS. Ele remove o header `Origin` antes de repassar,
  para os serviços não responderem CORS de novo (senão o navegador recebe `Access-Control-Allow-Origin` duplicado e bloqueia).
- **Rate limiting**: janela fixa por IP (padrão 300 requisições a cada 10 s) → `429 Too Many Requests`.
- **Correlation id**: cada requisição recebe `X-Correlation-Id`, repassado ao serviço e devolvido na resposta.
- **Autenticação**: o gateway **não** valida o JWT, só repassa o header `Authorization`; cada serviço valida o token.

## Endpoints próprios

| Rota | Descrição |
|---|---|
| `GET /health` | o gateway está de pé |
| `GET /gateway/status` | chama o `/health` de cada serviço e mostra quem está no ar e a latência |

## Trocar endereços sem mexer no código

```bash
ReverseProxy__Clusters__core__Destinations__d1__Address=http://localhost:8081/
ReverseProxy__Clusters__report__Destinations__d1__Address=http://localhost:8083/
```

## Rodar

```bash
docker compose up -d --build gateway
curl http://localhost:8080/gateway/status
```
