using System.Text.Json;
using AuditService.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuditService.Controllers;

[ApiController]
[Route("api/auditoria")]
[Authorize(Roles = "Admin")]
public class AuditoriaController : ControllerBase
{
    private readonly AuditDbContext _db;

    public AuditoriaController(AuditDbContext db) => _db = db;

    /// <summary>
    /// Consulta o histórico. Filtros (todos opcionais):
    /// userId, tipo (ex.: "user" ou "user.created"), de, ate (datas), page, pageSize.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult> Get(
        [FromQuery] int? userId,
        [FromQuery] string? tipo,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (userId.HasValue)
            query = query.Where(x => x.UserId == userId.Value);

        if (!string.IsNullOrWhiteSpace(tipo))
        {
            var t = tipo.Trim();
            query = query.Where(x => x.RoutingKey == t || x.RoutingKey.StartsWith(t + "."));
        }

        if (de.HasValue)
        {
            var inicio = de.Value.ToUniversalTime();
            query = query.Where(x => x.OcorridoEm >= inicio);
        }

        if (ate.HasValue)
        {
            // "ate=2026-12-07" (sem hora) inclui o dia inteiro
            var limite = (ate.Value.TimeOfDay == TimeSpan.Zero ? ate.Value.Date.AddDays(1) : ate.Value).ToUniversalTime();
            query = query.Where(x => x.OcorridoEm < limite);
        }

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(x => x.OcorridoEm)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var itens = rows.Select(x => new
        {
            x.Id,
            x.EventId,
            tipo = x.RoutingKey,
            x.UserId,
            ocorridoEm = DateTime.SpecifyKind(x.OcorridoEm, DateTimeKind.Utc),
            recebidoEm = DateTime.SpecifyKind(x.RecebidoEm, DateTimeKind.Utc),
            payload = JsonSerializer.Deserialize<JsonElement>(x.Payload)
        });

        return Ok(new { total, page, pageSize, itens });
    }
}
