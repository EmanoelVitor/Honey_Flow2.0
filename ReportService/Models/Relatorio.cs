using HoneyFlow.Grpc.Relatorio;

namespace ReportService.Models;

public enum TipoRelatorio
{
    Vendas,
    Perdas,
    Producao,
    Doacoes,
    Movimentacoes
}

public enum FormatoRelatorio
{
    Pdf,
    Csv
}

/// <summary>Filtro já validado vindo da query string.</summary>
public record FiltroRelatorio(
    TipoRelatorio Tipo,
    FormatoRelatorio Formato,
    int ApiarioId,          // 0 = todos os apiários do usuário
    DateOnly Inicio,
    DateOnly Fim);

/// <summary>Um indicador do bloco "Resumo" (ex.: "Receita total" = "R$ 1.250,00").</summary>
public record Indicador(string Rotulo, string Valor);

/// <summary>Uma linha da tabela mensal.</summary>
public record LinhaMensal(int Ano, int Mes, int Registros, decimal QuantidadeKg, decimal Valor);

/// <summary>Tudo o que os geradores (PDF e CSV) precisam para montar o arquivo.</summary>
public class RelatorioDados
{
    public required TipoRelatorio Tipo { get; init; }
    public required string Titulo { get; init; }
    public required string Escopo { get; init; }          // "Todos os apiários" ou nome do apiário
    public required DateOnly Inicio { get; init; }
    public required DateOnly Fim { get; init; }
    public DateTime GeradoEm { get; init; } = DateTime.Now;

    public List<Indicador> Indicadores { get; init; } = new();
    public List<LinhaMensal> Mensal { get; init; } = new();
    public List<Movimentacao> Movimentacoes { get; init; } = new();

    /// <summary>Mostrar coluna de valor (R$) nas tabelas?</summary>
    public bool MostrarValor => Tipo is TipoRelatorio.Vendas or TipoRelatorio.Movimentacoes;

    /// <summary>Mostrar coluna de colmeia nas tabelas?</summary>
    public bool MostrarColmeia => Tipo is TipoRelatorio.Producao or TipoRelatorio.Movimentacoes;

    /// <summary>Mostrar coluna de tipo (só faz sentido no relatório geral).</summary>
    public bool MostrarTipo => Tipo == TipoRelatorio.Movimentacoes;
}
