using Grpc.Core;
using HoneyFlow.Grpc.Relatorio;
using QuestPDF.Infrastructure;
using ReportService.Generators;
using ReportService.Models;
using ReportService.Services;

// QuestPDF: licença Community (gratuita para projetos acadêmicos / receita < 1M USD)
QuestPDF.Settings.License = LicenseType.Community;
// Não aborta o PDF se alguma fonte do container não tiver um caractere (usa o fallback)
QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------------
// Cliente gRPC -> Core (BackendApi). Endereço da porta HTTP/2 do Core.
// No Docker: Core__GrpcUrl=http://api:5001
// -----------------------------------------------------------------------------
var coreGrpcUrl = builder.Configuration["Core:GrpcUrl"] ?? "http://localhost:5001";
builder.Services.AddGrpcClient<RelatorioCore.RelatorioCoreClient>(o => o.Address = new Uri(coreGrpcUrl));
builder.Services.AddScoped<CoreGrpcClient>();
builder.Services.AddScoped<RelatorioService>();

// CORS só para rodar o front direto no serviço (sem gateway). Pelo gateway, quem responde CORS é ele.
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition")));

var app = builder.Build();

app.UseCors();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "report", core = coreGrpcUrl }));

// Lista o que o serviço sabe gerar (útil para a apresentação / documentação)
app.MapGet("/api/relatorios", () => Results.Ok(new
{
    tipos = Enum.GetNames<TipoRelatorio>().Select(n => n.ToLowerInvariant()),
    formatos = new[] { "pdf", "csv" },
    parametros = new[] { "apiarioId (opcional, 0 = todos)", "ano ou dataInicio/dataFim (yyyy-MM-dd)", "formato" },
    exemplo = "/api/relatorios/vendas?apiarioId=1&ano=2026&formato=pdf"
}));

// -----------------------------------------------------------------------------
// GET /api/relatorios/{tipo}?apiarioId=1&ano=2026&formato=pdf
// tipo: vendas | perdas | producao | doacoes | movimentacoes
// -----------------------------------------------------------------------------
app.MapGet("/api/relatorios/{tipo}", async (
    string tipo,
    int? apiarioId,
    int? ano,
    string? dataInicio,
    string? dataFim,
    string? formato,
    HttpRequest request,
    RelatorioService relatorios,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var authorization = request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(authorization))
        return Results.Problem("Envie o token JWT no header Authorization.", statusCode: StatusCodes.Status401Unauthorized);

    if (!Enum.TryParse<TipoRelatorio>(tipo, ignoreCase: true, out var tipoRelatorio))
        return Results.BadRequest(new { erro = $"Tipo inválido: '{tipo}'. Use vendas, perdas, producao, doacoes ou movimentacoes." });

    if (!Enum.TryParse<FormatoRelatorio>(formato ?? "pdf", ignoreCase: true, out var formatoRelatorio))
        return Results.BadRequest(new { erro = "Formato inválido. Use pdf ou csv." });

    if (!TentarPeriodo(ano, dataInicio, dataFim, out var inicio, out var fim, out var erroPeriodo))
        return Results.BadRequest(new { erro = erroPeriodo });

    var filtro = new FiltroRelatorio(tipoRelatorio, formatoRelatorio, apiarioId ?? 0, inicio, fim);

    try
    {
        var dados = await relatorios.MontarAsync(filtro, authorization, ct);

        var nome = $"relatorio-{tipoRelatorio.ToString().ToLowerInvariant()}-{inicio:yyyyMMdd}-{fim:yyyyMMdd}";
        logger.LogInformation("Relatório {Tipo} ({Formato}) gerado: {Qtd} movimentações", tipoRelatorio, formatoRelatorio, dados.Movimentacoes.Count);

        return formatoRelatorio == FormatoRelatorio.Csv
            ? Results.File(CsvGenerator.Gerar(dados), "text/csv; charset=utf-8", $"{nome}.csv")
            : Results.File(PdfGenerator.Gerar(dados), "application/pdf", $"{nome}.pdf");
    }
    catch (RpcException ex)
    {
        // Traduz o status gRPC do Core para HTTP
        logger.LogWarning("Core respondeu {Status} via gRPC: {Detalhe}", ex.StatusCode, ex.Status.Detail);
        var status = ex.StatusCode switch
        {
            StatusCode.Unauthenticated => StatusCodes.Status401Unauthorized,
            StatusCode.PermissionDenied => StatusCodes.Status403Forbidden,
            StatusCode.NotFound => StatusCodes.Status404NotFound,
            StatusCode.InvalidArgument => StatusCodes.Status400BadRequest,
            StatusCode.DeadlineExceeded => StatusCodes.Status504GatewayTimeout,
            _ => StatusCodes.Status503ServiceUnavailable
        };
        return Results.Problem(
            detail: string.IsNullOrWhiteSpace(ex.Status.Detail) ? "Core indisponível." : ex.Status.Detail,
            statusCode: status);
    }
});

app.Run();

// -----------------------------------------------------------------------------
// Período: "ano" OU "dataInicio/dataFim". Sem nada = ano atual.
// -----------------------------------------------------------------------------
static bool TentarPeriodo(int? ano, string? dataInicio, string? dataFim,
    out DateOnly inicio, out DateOnly fim, out string erro)
{
    erro = string.Empty;
    var anoAtual = DateTime.Today.Year;

    if (!string.IsNullOrWhiteSpace(dataInicio) || !string.IsNullOrWhiteSpace(dataFim))
    {
        inicio = DateOnly.MinValue;
        fim = DateOnly.MaxValue;
        var okInicio = string.IsNullOrWhiteSpace(dataInicio) || DateOnly.TryParseExact(dataInicio, "yyyy-MM-dd", out inicio);
        var okFim = string.IsNullOrWhiteSpace(dataFim) || DateOnly.TryParseExact(dataFim, "yyyy-MM-dd", out fim);
        if (!okInicio || !okFim)
        {
            erro = "Datas devem estar no formato yyyy-MM-dd.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(dataInicio)) inicio = new DateOnly(fim.Year, 1, 1);
        if (string.IsNullOrWhiteSpace(dataFim)) fim = new DateOnly(inicio.Year, 12, 31);
    }
    else
    {
        var a = ano ?? anoAtual;
        if (a < 2000 || a > anoAtual + 1)
        {
            inicio = fim = default;
            erro = "Ano fora do intervalo aceito.";
            return false;
        }
        inicio = new DateOnly(a, 1, 1);
        fim = new DateOnly(a, 12, 31);
    }

    if (fim < inicio)
    {
        erro = "dataFim deve ser maior ou igual a dataInicio.";
        return false;
    }
    return true;
}
