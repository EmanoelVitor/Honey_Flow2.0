using System.Text;
using ClimaService.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------------
// Segredo JWT — o MESMO usado pelo BackendApi (AppSettings:Token).
// Vem de variável de ambiente (AppSettings__Token); nunca fica no código.
// -----------------------------------------------------------------------------
var tokenKey = builder.Configuration["AppSettings:Token"];
if (string.IsNullOrWhiteSpace(tokenKey))
    throw new InvalidOperationException(
        "Segredo JWT não configurado. Defina a variável de ambiente AppSettings__Token (mesmo valor do BackendApi).");

// -----------------------------------------------------------------------------
// Serviços
// -----------------------------------------------------------------------------
builder.Services.AddMemoryCache();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Honey Flow — Clima Service", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Informe: Bearer {token}",
        In = ParameterLocation.Header,
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHttpClient<IWeatherProvider, OpenMeteoClient>((sp, client) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(cfg["OpenMeteo:BaseUrl"] ?? "https://api.open-meteo.com/");
    client.Timeout = TimeSpan.FromSeconds(cfg.GetValue("OpenMeteo:TimeoutSeconds", 10));
});
builder.Services.AddScoped<IColheitaService, ColheitaService>();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddPolicy("AllowFrontend", p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey)),
            ValidateIssuer = false,
            ValidateAudience = false
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();

// -----------------------------------------------------------------------------
// Endpoints
// -----------------------------------------------------------------------------
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "clima-service" }));

app.MapGet("/api/clima/colheita", async (
        double? lat, double? lon, IColheitaService service, CancellationToken ct) =>
    {
        if (lat is null || lon is null)
            return Results.BadRequest(new { message = "Informe os parâmetros 'lat' e 'lon'." });

        if (lat is < -90 or > 90 || lon is < -180 or > 180)
            return Results.BadRequest(new { message = "Coordenadas fora do intervalo válido." });

        try
        {
            var resultado = await service.ObterSugestaoAsync(lat.Value, lon.Value, ct);
            return Results.Ok(resultado);
        }
        catch (WeatherProviderException ex)
        {
            return Results.Json(new { message = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
        }
    })
    .RequireAuthorization()
    .WithName("SugestaoColheita")
    .WithSummary("Sugere o melhor período de colheita a partir das coordenadas do apiário.")
    .WithTags("Clima");

app.Run();
