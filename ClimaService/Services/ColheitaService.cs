using ClimaService.Models;
using Microsoft.Extensions.Caching.Memory;

namespace ClimaService.Services;

public interface IColheitaService
{
    Task<SugestaoColheitaResponse> ObterSugestaoAsync(double latitude, double longitude, CancellationToken ct);
}

public class ColheitaService(IWeatherProvider provider, IMemoryCache cache, IConfiguration config) : IColheitaService
{
    public async Task<SugestaoColheitaResponse> ObterSugestaoAsync(double latitude, double longitude, CancellationToken ct)
    {
        // Arredonda para ~1 km: apiários próximos compartilham a mesma consulta (menos chamadas externas).
        var lat = Math.Round(latitude, 2);
        var lon = Math.Round(longitude, 2);
        var key = $"colheita:{lat:F2}:{lon:F2}";

        if (cache.TryGetValue(key, out SugestaoColheitaResponse? cached) && cached is not null)
            return cached;

        var previsao = await provider.ObterPrevisaoAsync(lat, lon, ct);

        var dias = previsao.Dias.Select(HarvestAdvisor.AvaliarDia).ToList();
        var janela = HarvestAdvisor.MelhorJanela(dias);

        var resposta = new SugestaoColheitaResponse(
            Latitude: lat,
            Longitude: lon,
            Timezone: previsao.Timezone,
            GeradoEmUtc: DateTime.UtcNow,
            Atual: previsao.Atual,
            Dias: dias,
            MelhorJanela: janela,
            Recomendacao: HarvestAdvisor.Recomendar(janela));

        var minutos = config.GetValue("Cache:Minutes", 30);
        cache.Set(key, resposta, TimeSpan.FromMinutes(minutos));
        return resposta;
    }
}
