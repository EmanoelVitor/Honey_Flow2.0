namespace ClimaService.Models;

public record ClimaAtual(
    double Temperatura,
    int Umidade,
    double VentoKmh,
    int CodigoTempo,
    string Condicao);

public record DiaPrevisao(
    DateOnly Data,
    int CodigoTempo,
    string Condicao,
    double TempMax,
    double TempMin,
    double ChuvaMm,
    int ProbabilidadeChuva,
    double VentoMaxKmh,
    int Score,
    string Classificacao,
    List<string> Motivos);

public record JanelaColheita(
    DateOnly Inicio,
    DateOnly Fim,
    int ScoreMedio,
    string Resumo);

public record SugestaoColheitaResponse(
    double Latitude,
    double Longitude,
    string Timezone,
    DateTime GeradoEmUtc,
    ClimaAtual Atual,
    List<DiaPrevisao> Dias,
    JanelaColheita? MelhorJanela,
    string Recomendacao);

/// <summary>Dados brutos já normalizados vindos da API externa.</summary>
public record PrevisaoBruta(
    string Timezone,
    ClimaAtual Atual,
    List<DiaBruto> Dias);

public record DiaBruto(
    DateOnly Data,
    int CodigoTempo,
    double TempMax,
    double TempMin,
    double ChuvaMm,
    int ProbabilidadeChuva,
    double VentoMaxKmh);
