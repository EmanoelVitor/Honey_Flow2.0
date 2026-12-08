using System.Globalization;
using System.Text.Json.Serialization;
using ClimaService.Models;

namespace ClimaService.Services;

public interface IWeatherProvider
{
    Task<PrevisaoBruta> ObterPrevisaoAsync(double latitude, double longitude, CancellationToken ct);
}

/// <summary>Falha ao consultar o provedor externo de clima.</summary>
public class WeatherProviderException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>
/// Cliente da API Open-Meteo (gratuita, sem chave de API).
/// Docs: https://open-meteo.com/en/docs
/// </summary>
public class OpenMeteoClient(HttpClient http, IConfiguration config, ILogger<OpenMeteoClient> logger)
    : IWeatherProvider
{
    public async Task<PrevisaoBruta> ObterPrevisaoAsync(double latitude, double longitude, CancellationToken ct)
    {
        var days = config.GetValue("OpenMeteo:ForecastDays", 7);
        var inv = CultureInfo.InvariantCulture;

        var url = "v1/forecast"
            + $"?latitude={latitude.ToString("F4", inv)}"
            + $"&longitude={longitude.ToString("F4", inv)}"
            + "&current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,precipitation_probability_max,wind_speed_10m_max"
            + "&wind_speed_unit=kmh"
            + "&timezone=auto"
            + $"&forecast_days={days}";

        OpenMeteoResponse? body;
        try
        {
            body = await http.GetFromJsonAsync<OpenMeteoResponse>(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogError(ex, "Falha ao consultar a Open-Meteo");
            throw new WeatherProviderException("Não foi possível consultar o serviço de clima no momento.", ex);
        }

        if (body?.Current is null || body.Daily is null)
            throw new WeatherProviderException("Resposta inesperada do serviço de clima.");

        var d = body.Daily;
        var dias = new List<DiaBruto>();
        for (var i = 0; i < d.Time.Count; i++)
        {
            dias.Add(new DiaBruto(
                Data: DateOnly.Parse(d.Time[i], inv),
                CodigoTempo: d.WeatherCode.ElementAtOrDefault(i) ?? 0,
                TempMax: d.TempMax.ElementAtOrDefault(i) ?? 0,
                TempMin: d.TempMin.ElementAtOrDefault(i) ?? 0,
                ChuvaMm: d.PrecipitationSum.ElementAtOrDefault(i) ?? 0,
                ProbabilidadeChuva: (int)Math.Round(d.PrecipitationProbMax.ElementAtOrDefault(i) ?? 0),
                VentoMaxKmh: d.WindMax.ElementAtOrDefault(i) ?? 0));
        }

        var c = body.Current;
        var atual = new ClimaAtual(
            Temperatura: c.Temperature,
            Umidade: (int)Math.Round(c.Humidity),
            VentoKmh: c.Wind,
            CodigoTempo: c.WeatherCode,
            Condicao: WeatherCodes.Descrever(c.WeatherCode));

        return new PrevisaoBruta(body.Timezone ?? "UTC", atual, dias);
    }

    // ---- DTOs de desserialização da Open-Meteo ----
    internal sealed class OpenMeteoResponse
    {
        [JsonPropertyName("timezone")] public string? Timezone { get; set; }
        [JsonPropertyName("current")] public CurrentBlock? Current { get; set; }
        [JsonPropertyName("daily")] public DailyBlock? Daily { get; set; }
    }

    internal sealed class CurrentBlock
    {
        [JsonPropertyName("temperature_2m")] public double Temperature { get; set; }
        [JsonPropertyName("relative_humidity_2m")] public double Humidity { get; set; }
        [JsonPropertyName("wind_speed_10m")] public double Wind { get; set; }
        [JsonPropertyName("weather_code")] public int WeatherCode { get; set; }
    }

    internal sealed class DailyBlock
    {
        [JsonPropertyName("time")] public List<string> Time { get; set; } = [];
        [JsonPropertyName("weather_code")] public List<int?> WeatherCode { get; set; } = [];
        [JsonPropertyName("temperature_2m_max")] public List<double?> TempMax { get; set; } = [];
        [JsonPropertyName("temperature_2m_min")] public List<double?> TempMin { get; set; } = [];
        [JsonPropertyName("precipitation_sum")] public List<double?> PrecipitationSum { get; set; } = [];
        [JsonPropertyName("precipitation_probability_max")] public List<double?> PrecipitationProbMax { get; set; } = [];
        [JsonPropertyName("wind_speed_10m_max")] public List<double?> WindMax { get; set; } = [];
    }
}
