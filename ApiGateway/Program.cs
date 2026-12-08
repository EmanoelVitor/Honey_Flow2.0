using System.Diagnostics;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

// =============================================================================
// API Gateway (YARP) — ponto único de entrada do frontend.
//
//   /api/relatorios/** -> Report Service
//   /api/clima/**      -> Clima Service
//   /api/auditoria/**  -> Audit Service
//   /ws/**             -> Notification Service (WebSocket)
//   /api/**            -> Core (BackendApi)
//
// As rotas e os endereços ficam no appsettings.json (seção ReverseProxy) e podem
// ser trocados por variável de ambiente, ex.:
//   ReverseProxy__Clusters__core__Destinations__d1__Address=http://localhost:8081/
// =============================================================================

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// CORS centralizado no gateway. O header Origin é removido antes de repassar
// (transform RequestHeaderRemove), então os serviços não respondem CORS de novo
// e o navegador não recebe Access-Control-Allow-Origin duplicado.
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddPolicy("frontend", p => p
    .WithOrigins(origins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition", "X-Correlation-Id")));

// Limite de requisições por IP (protege os serviços de rajadas)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("por-ip", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:PermitLimit", 300),
            Window = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimit:WindowSeconds", 10)),
            QueueLimit = 0
        }));
});

builder.Services.AddHttpClient("status", c => c.Timeout = TimeSpan.FromSeconds(3));

var app = builder.Build();

// Correlation id: o mesmo id segue para o serviço de destino (header repassado pelo YARP)
// e volta na resposta — ajuda a seguir uma requisição nos logs de cada container.
app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Headers.TryGetValue("X-Correlation-Id", out var correlationId) || string.IsNullOrWhiteSpace(correlationId))
    {
        correlationId = Guid.NewGuid().ToString("N")[..12];
        ctx.Request.Headers["X-Correlation-Id"] = correlationId;
    }
    ctx.Response.Headers["X-Correlation-Id"] = correlationId;

    var sw = Stopwatch.StartNew();
    await next();
    app.Logger.LogInformation("[{Id}] {Metodo} {Caminho} -> {Status} em {Ms} ms",
        correlationId.ToString(), ctx.Request.Method, ctx.Request.Path, ctx.Response.StatusCode, sw.ElapsedMilliseconds);
});

app.UseCors();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "gateway" }));

// Situação de cada serviço atrás do gateway (chama o /health de cada destino).
// Bom para a apresentação: GET http://localhost:8080/gateway/status
app.MapGet("/gateway/status", async (IConfiguration config, IHttpClientFactory factory) =>
{
    var http = factory.CreateClient("status");
    var clusters = config.GetSection("ReverseProxy:Clusters").GetChildren();

    var checagens = clusters.Select(async cluster =>
    {
        var endereco = cluster.GetSection("Destinations").GetChildren().FirstOrDefault()?["Address"];
        if (string.IsNullOrWhiteSpace(endereco))
            return new { servico = cluster.Key, endereco = "", status = "sem destino", ms = 0L };

        var sw = Stopwatch.StartNew();
        try
        {
            using var resp = await http.GetAsync(new Uri(new Uri(endereco), "health"));
            return new { servico = cluster.Key, endereco, status = resp.IsSuccessStatusCode ? "ok" : $"http {(int)resp.StatusCode}", ms = sw.ElapsedMilliseconds };
        }
        catch (Exception ex)
        {
            return new { servico = cluster.Key, endereco, status = $"fora do ar ({ex.GetType().Name})", ms = sw.ElapsedMilliseconds };
        }
    });

    var resultado = await Task.WhenAll(checagens);
    return Results.Ok(new { gateway = "ok", verificadoEm = DateTime.Now, servicos = resultado });
}).RequireCors("frontend");

app.MapReverseProxy();

app.Run();
