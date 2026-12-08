#!/usr/bin/env python3
"""
Publica um evento de teste no RabbitMQ (via API de management, porta 15672),
para testar o Notification Service SEM depender do Core.

Uso:
  python3 scripts/publish-test-event.py <userId> [venda|apiario|estoque|usuario]

Exemplo:
  python3 scripts/publish-test-event.py 1 venda
"""
import base64, json, sys, urllib.request
from datetime import datetime, timezone

HOST, USER, PWD = "localhost", "guest", "guest"
EXCHANGE = "honeyflow.events"

EVENTS = {
    "venda":   ("venda.registrada", {"apiarioId": 1, "quantidadeKg": 12.5, "valor": 250.0}),
    "apiario": ("apiario.criado",   {"apiarioId": 7}),
    "estoque": ("estoque.baixo",    {"apiarioId": 1, "estoqueKg": 3.2}),
    "usuario": ("usuario.criado",   {}),
}

user_id = int(sys.argv[1]) if len(sys.argv) > 1 else 1
kind = sys.argv[2] if len(sys.argv) > 2 else "venda"
routing_key, data = EVENTS[kind]

payload = json.dumps({
    "eventType": routing_key,
    "userId": user_id,
    "occurredAt": datetime.now(timezone.utc).isoformat(),
    "data": data,
})

body = json.dumps({
    "properties": {"content_type": "application/json", "delivery_mode": 2},
    "routing_key": routing_key,
    "payload": payload,
    "payload_encoding": "string",
}).encode()

req = urllib.request.Request(
    f"http://{HOST}:15672/api/exchanges/%2F/{EXCHANGE}/publish", data=body, method="POST")
req.add_header("Content-Type", "application/json")
req.add_header("Authorization", "Basic " + base64.b64encode(f"{USER}:{PWD}".encode()).decode())

with urllib.request.urlopen(req) as r:
    print("publicado:", routing_key, "->", r.read().decode())
