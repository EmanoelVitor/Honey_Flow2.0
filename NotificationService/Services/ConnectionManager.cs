using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NotificationService.Models;

namespace NotificationService.Services;

/// <summary>Guarda os WebSockets abertos, agrupados por usuário.</summary>
public class ConnectionManager
{
    private sealed class Client(WebSocket socket)
    {
        public WebSocket Socket { get; } = socket;
        // WebSocket não aceita dois SendAsync ao mesmo tempo.
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<int, ConcurrentDictionary<Guid, Client>> _users = new();
    private readonly ILogger<ConnectionManager> _logger;

    public ConnectionManager(ILogger<ConnectionManager> logger) => _logger = logger;

    public Guid Add(int userId, WebSocket socket)
    {
        var id = Guid.NewGuid();
        _users.GetOrAdd(userId, _ => new()).TryAdd(id, new Client(socket));
        _logger.LogInformation("WS conectado: usuário {UserId} ({Count} conexão(ões))", userId, Count(userId));
        return id;
    }

    public void Remove(int userId, Guid connectionId)
    {
        if (_users.TryGetValue(userId, out var set))
        {
            set.TryRemove(connectionId, out _);
            if (set.IsEmpty) _users.TryRemove(userId, out _);
        }
        _logger.LogInformation("WS desconectado: usuário {UserId}", userId);
    }

    public int Count(int userId) => _users.TryGetValue(userId, out var s) ? s.Count : 0;

    /// <summary>Envia a notificação para todas as abas abertas do usuário.</summary>
    public async Task SendToUserAsync(int userId, NotificationMessage message, CancellationToken ct = default)
    {
        if (!_users.TryGetValue(userId, out var set) || set.IsEmpty)
        {
            _logger.LogInformation("Usuário {UserId} offline; notificação {Event} descartada.", userId, message.EventType);
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, Json));

        foreach (var (connId, client) in set)
        {
            try
            {
                await client.SendLock.WaitAsync(ct);
                try
                {
                    if (client.Socket.State == WebSocketState.Open)
                        await client.Socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
                }
                finally { client.SendLock.Release(); }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao enviar para conexão {ConnId}; removendo.", connId);
                set.TryRemove(connId, out _);
            }
        }
    }
}
