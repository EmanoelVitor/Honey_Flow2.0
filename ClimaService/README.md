# Clima Service

Microsserviço do Honey Flow que consulta a API externa de clima (**Open-Meteo**, gratuita e sem chave) a partir das
coordenadas de um apiário e sugere o melhor período de colheita.

| Item | Valor |
|---|---|
| Stack | .NET 9 (Minimal API) |
| Entrada | REST (frontend → Clima Service), autenticado com o JWT do Core |
| Saída | REST externo (Clima Service → Open-Meteo) |
| Porta (Compose) | `8084` → `80` |
| Swagger | `http://localhost:8084/swagger` |

## Endpoint

`GET /api/clima/colheita?lat={latitude}&lon={longitude}` (header `Authorization: Bearer <token>`)

No Core, `Coord_Y` = latitude e `Coord_X` = longitude.

Retorna clima atual, previsão de 7 dias com nota de 0–100 por dia, a melhor janela de colheita e um texto de recomendação.
Erros: `400` (coordenadas ausentes/inválidas), `401` (sem token), `502` (Open-Meteo indisponível).

## Regras da pontuação (`Services/HarvestAdvisor.cs`)

Cada dia começa em 100 e perde pontos por: chuva (volume e probabilidade), trovoada, temperatura máxima fora de
22–32 °C e vento ≥ 15 km/h. Notas: ≥ 75 Ótimo, ≥ 55 Bom, ≥ 35 Regular, abaixo disso Desfavorável.
A melhor janela são 2 dias seguidos com nota ≥ 55 (ou o melhor dia isolado, se não houver).

## Configuração

| Variável | Descrição |
|---|---|
| `AppSettings__Token` | **Obrigatória.** Mesmo segredo JWT do BackendApi. No Compose vem de `JWT_SECRET` (arquivo `.env`) |
| `Cors__AllowedOrigins__0` | Origem permitida do frontend (padrão `http://localhost:5173`) |
| `Cache__Minutes` | Tempo de cache por coordenada (padrão 30) |

## Rodar

```bash
cp .env.example .env          # na raiz; preencha JWT_SECRET com o segredo do Core
docker compose up --build clima-service
```
