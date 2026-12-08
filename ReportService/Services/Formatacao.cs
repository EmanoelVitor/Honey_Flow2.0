using System.Globalization;
using HoneyFlow.Grpc.Relatorio;

namespace ReportService.Services;

/// <summary>Formatação pt-BR usada no PDF e no CSV.</summary>
public static class Formatacao
{
    public static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Kg(decimal valor) => valor.ToString("#,##0.###", PtBr) + " kg";
    public static string Numero(decimal valor) => valor.ToString("#,##0.###", PtBr);
    public static string Moeda(decimal valor) => valor.ToString("C2", PtBr);
    public static string Data(DateOnly data) => data.ToString("dd/MM/yyyy", PtBr);
    public static string DataHora(DateTime data) => data.ToString("dd/MM/yyyy HH:mm", PtBr);
    public static string Percentual(decimal valor) => valor.ToString("0.#", PtBr) + "%";

    public static string MesAno(int ano, int mes) =>
        $"{PtBr.TextInfo.ToTitleCase(PtBr.DateTimeFormat.GetMonthName(mes))}/{ano}";

    public static string Tipo(TipoMovimento tipo) => tipo switch
    {
        TipoMovimento.Colheita => "Colheita",
        TipoMovimento.Venda => "Venda",
        TipoMovimento.Perda => "Perda",
        TipoMovimento.Doacao => "Doação",
        _ => "—"
    };

    /// <summary>Converte "yyyy-MM-dd" (formato do gRPC) para DateOnly.</summary>
    public static DateOnly LerData(string valor) =>
        DateOnly.ParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
