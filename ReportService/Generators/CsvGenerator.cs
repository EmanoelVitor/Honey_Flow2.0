using System.Text;
using ReportService.Models;
using static ReportService.Services.Formatacao;

namespace ReportService.Generators;

/// <summary>
/// CSV no padrão do Excel em português: separador ";", vírgula decimal e UTF-8 com BOM
/// (sem o BOM o Excel abre os acentos quebrados).
/// Uma linha por movimentação, para o usuário filtrar/somar na planilha.
/// </summary>
public static class CsvGenerator
{
    private const char Sep = ';';

    public static byte[] Gerar(RelatorioDados dados)
    {
        var sb = new StringBuilder();

        sb.AppendLine(Linha("Data", "Apiário", "Tipo", "Quantidade (kg)", "Valor (R$)", "Colmeia", "Observação"));

        foreach (var m in dados.Movimentacoes)
        {
            sb.AppendLine(Linha(
                Data(LerData(m.Data)),
                m.ApiarioDescricao,
                Tipo(m.Tipo),
                Numero((decimal)m.QuantidadeKg),
                ((decimal)m.Valor).ToString("0.00", PtBr),
                m.ColmeiaId > 0 ? m.ColmeiaId.ToString() : "",
                m.Observacao));
        }

        var bom = Encoding.UTF8.GetPreamble();
        var corpo = Encoding.UTF8.GetBytes(sb.ToString());
        return [.. bom, .. corpo];
    }

    private static string Linha(params string[] campos) =>
        string.Join(Sep, campos.Select(Escapar));

    private static string Escapar(string? campo)
    {
        campo ??= string.Empty;
        if (campo.IndexOfAny([Sep, '"', '\n', '\r']) < 0)
            return campo;
        return $"\"{campo.Replace("\"", "\"\"")}\"";
    }
}
