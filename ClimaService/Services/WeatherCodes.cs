namespace ClimaService.Services;

/// <summary>Traduz os códigos WMO (usados pela Open-Meteo) para português.</summary>
public static class WeatherCodes
{
    public static string Descrever(int code) => code switch
    {
        0 => "Céu limpo",
        1 => "Predominantemente limpo",
        2 => "Parcialmente nublado",
        3 => "Nublado",
        45 or 48 => "Neblina",
        51 or 53 or 55 => "Garoa",
        56 or 57 => "Garoa congelante",
        61 => "Chuva fraca",
        63 => "Chuva moderada",
        65 => "Chuva forte",
        66 or 67 => "Chuva congelante",
        71 or 73 or 75 or 77 => "Neve",
        80 => "Pancadas de chuva fracas",
        81 => "Pancadas de chuva moderadas",
        82 => "Pancadas de chuva fortes",
        85 or 86 => "Pancadas de neve",
        95 => "Trovoada",
        96 or 99 => "Trovoada com granizo",
        _ => "Condição desconhecida"
    };

    public static bool EhTrovoada(int code) => code >= 95;
}
