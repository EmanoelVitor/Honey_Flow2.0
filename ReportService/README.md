# Report Service

Microsserviço que gera **relatórios em PDF e CSV** de vendas, perdas, produção, doações e movimentações.
Ele **não tem banco próprio**: busca os dados no Core (BackendApi) via **gRPC** e devolve o arquivo via **REST**.

```
Frontend ──REST──> API Gateway ──REST──> Report Service ──gRPC (HTTP/2)──> Core (BackendApi) ──> SQL Server
```

## Comunicação

| De → Para | Tecnologia | Detalhe |
|---|---|---|
| Frontend → Report | HTTP/REST (pelo gateway) | `GET /api/relatorios/{tipo}` devolve o arquivo |
| Report → Core | gRPC | contrato em `Protos/relatorio.proto` (cópia do `BackendApi/Protos/relatorio.proto`) |

O JWT do usuário é repassado no metadata gRPC `authorization`. Quem valida o token e garante que o usuário
só vê os próprios apiários é o Core (o Report Service não guarda a chave JWT).

## Endpoints

| Método | Rota | Descrição |
|---|---|---|
| GET | `/health` | status do serviço |
| GET | `/api/relatorios` | tipos e formatos disponíveis |
| GET | `/api/relatorios/{tipo}` | gera o relatório |

`tipo`: `vendas`, `perdas`, `producao`, `doacoes`, `movimentacoes`

Query string:

| Parâmetro | Obrigatório | Exemplo |
|---|---|---|
| `apiarioId` | não (sem ele = todos os apiários) | `1` |
| `ano` | não (padrão: ano atual) | `2026` |
| `dataInicio` / `dataFim` | não (substituem `ano`) | `2026-01-01` |
| `formato` | não (padrão: `pdf`) | `csv` |

Exemplo:

```bash
curl -H "Authorization: Bearer $TOKEN" \
  "http://localhost:8080/api/relatorios/vendas?apiarioId=1&ano=2026&formato=pdf" -o vendas.pdf
```

## gRPC usado (Core)

| RPC | Uso no relatório |
|---|---|
| `ListarApiarios` | nome do escopo "Todos os apiários" |
| `ObterResumoApiario` | nome do apiário, estoque atual, colmeias ativas |
| `ListarMovimentacoes` | linhas do relatório (filtro por apiário, tipo e período) |

Erros gRPC viram HTTP: `Unauthenticated→401`, `NotFound→404`, `InvalidArgument→400`, `Unavailable→503`.

## O que tem em cada relatório

- **PDF** (QuestPDF): cabeçalho, indicadores (ex.: receita, preço médio, taxa de perda), tabela mensal com barra proporcional e detalhamento.
- **CSV**: uma linha por movimentação, separador `;`, vírgula decimal e UTF-8 com BOM (abre direto no Excel em português).

## Configuração

| Variável | Padrão | Descrição |
|---|---|---|
| `Core__GrpcUrl` | `http://localhost:5001` | porta gRPC (HTTP/2) do Core |
| `Core__TimeoutSegundos` | `15` | deadline das chamadas gRPC |

## Rodar

```bash
docker compose up -d --build report-service
```

Local (precisa do Core rodando com a porta gRPC 5001):

```bash
cd ReportService && dotnet run --urls http://localhost:8083
```
