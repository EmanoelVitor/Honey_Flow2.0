using ClimaService.Models;

namespace ClimaService.Services;

/// <summary>
/// Regras de negócio: pontua cada dia (0–100) para colheita de mel e sugere a melhor janela.
///
/// Racional apícola:
///  - Dias secos e ensolarados: abelhas campeiras estão fora da colmeia e ficam menos defensivas.
///  - Chuva/umidade alta: o mel absorve água (risco de fermentação) e as abelhas ficam agitadas.
///  - Frio (&lt; 18 °C): abelhas aglomeradas na colmeia, mais agressivas ao serem abertas.
///  - Calor extremo (&gt; 32 °C): estresse térmico e favos frágeis.
///  - Vento forte: dificulta o manejo e aumenta a defensividade.
/// </summary>
public static class HarvestAdvisor
{
    public const int ScoreMinimoFavoravel = 55;
    private const int TamanhoJanelaDias = 2;

    public static DiaPrevisao AvaliarDia(DiaBruto d)
    {
        var score = 100;
        var motivos = new List<string>();

        // Chuva (volume + probabilidade)
        if (d.ChuvaMm >= 5) { score -= 60; motivos.Add($"Chuva forte prevista ({d.ChuvaMm:0.#} mm)"); }
        else if (d.ChuvaMm >= 1) { score -= 35; motivos.Add($"Chuva prevista ({d.ChuvaMm:0.#} mm)"); }

        if (d.ProbabilidadeChuva >= 70) { score -= 30; motivos.Add($"Alta probabilidade de chuva ({d.ProbabilidadeChuva}%)"); }
        else if (d.ProbabilidadeChuva >= 40) { score -= 15; motivos.Add($"Probabilidade moderada de chuva ({d.ProbabilidadeChuva}%)"); }

        // Trovoada
        if (WeatherCodes.EhTrovoada(d.CodigoTempo)) { score -= 40; motivos.Add("Risco de trovoada"); }

        // Temperatura máxima
        if (d.TempMax < 18) { score -= 40; motivos.Add($"Muito frio ({d.TempMax:0.#} °C)"); }
        else if (d.TempMax < 22) { score -= 15; motivos.Add($"Temperatura baixa ({d.TempMax:0.#} °C)"); }
        else if (d.TempMax > 35) { score -= 35; motivos.Add($"Calor extremo ({d.TempMax:0.#} °C)"); }
        else if (d.TempMax > 32) { score -= 15; motivos.Add($"Muito quente ({d.TempMax:0.#} °C)"); }

        // Vento
        if (d.VentoMaxKmh >= 25) { score -= 35; motivos.Add($"Vento forte ({d.VentoMaxKmh:0} km/h)"); }
        else if (d.VentoMaxKmh >= 15) { score -= 15; motivos.Add($"Vento moderado ({d.VentoMaxKmh:0} km/h)"); }

        score = Math.Clamp(score, 0, 100);
        if (motivos.Count == 0) motivos.Add("Condições ideais para o manejo");

        return new DiaPrevisao(
            Data: d.Data,
            CodigoTempo: d.CodigoTempo,
            Condicao: WeatherCodes.Descrever(d.CodigoTempo),
            TempMax: d.TempMax,
            TempMin: d.TempMin,
            ChuvaMm: d.ChuvaMm,
            ProbabilidadeChuva: d.ProbabilidadeChuva,
            VentoMaxKmh: d.VentoMaxKmh,
            Score: score,
            Classificacao: Classificar(score),
            Motivos: motivos);
    }

    public static string Classificar(int score) => score switch
    {
        >= 75 => "Ótimo",
        >= ScoreMinimoFavoravel => "Bom",
        >= 35 => "Regular",
        _ => "Desfavorável"
    };

    /// <summary>
    /// Procura a melhor janela de dias consecutivos (todos favoráveis).
    /// Prefere janelas de <see cref="TamanhoJanelaDias"/> dias; se não houver, usa o melhor dia isolado.
    /// </summary>
    public static JanelaColheita? MelhorJanela(IReadOnlyList<DiaPrevisao> dias)
    {
        JanelaColheita? melhor = null;

        for (var tamanho = TamanhoJanelaDias; tamanho >= 1 && melhor is null; tamanho--)
        {
            for (var i = 0; i + tamanho <= dias.Count; i++)
            {
                var janela = dias.Skip(i).Take(tamanho).ToList();
                if (janela.Any(x => x.Score < ScoreMinimoFavoravel)) continue;

                var media = (int)Math.Round(janela.Average(x => x.Score));
                if (melhor is null || media > melhor.ScoreMedio)
                {
                    melhor = new JanelaColheita(
                        Inicio: janela[0].Data,
                        Fim: janela[^1].Data,
                        ScoreMedio: media,
                        Resumo: Resumir(janela));
                }
            }
        }

        return melhor;
    }

    public static string Recomendar(JanelaColheita? janela)
    {
        if (janela is null)
            return "Nenhum dia favorável nos próximos dias. Evite abrir as colmeias e aguarde uma nova previsão.";

        var periodo = janela.Inicio == janela.Fim
            ? $"{janela.Inicio:dd/MM}"
            : $"{janela.Inicio:dd/MM} a {janela.Fim:dd/MM}";

        return $"Melhor período para colheita: {periodo}. {janela.Resumo}";
    }

    private static string Resumir(List<DiaPrevisao> janela)
    {
        var tMin = janela.Min(x => x.TempMax);
        var tMax = janela.Max(x => x.TempMax);
        var chuva = janela.Max(x => x.ProbabilidadeChuva);
        var vento = janela.Max(x => x.VentoMaxKmh);
        var temp = tMin == tMax ? $"{tMin:0} °C" : $"{tMin:0}–{tMax:0} °C";
        return $"Máx. de {temp}, chance de chuva até {chuva}% e vento até {vento:0} km/h.";
    }
}
