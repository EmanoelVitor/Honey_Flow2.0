using HoneyFlow.Grpc.Relatorio;
using ReportService.Models;
using static ReportService.Services.Formatacao;

namespace ReportService.Services;

/// <summary>
/// Busca os dados no Core (gRPC) e calcula resumo + série mensal.
/// Não sabe nada de PDF/CSV: só monta o <see cref="RelatorioDados"/>.
/// </summary>
public class RelatorioService
{
    private readonly CoreGrpcClient _core;

    public RelatorioService(CoreGrpcClient core)
    {
        _core = core;
    }

    public async Task<RelatorioDados> MontarAsync(FiltroRelatorio filtro, string authorization, CancellationToken ct)
    {
        // 1) Nome do apiário (ou "Todos") — também confirma que o apiário é do usuário
        ResumoApiarioResponse? resumoApiario = null;
        string escopo;
        if (filtro.ApiarioId > 0)
        {
            resumoApiario = await _core.ObterResumoAsync(authorization, filtro.ApiarioId, ct);
            escopo = resumoApiario.Apiario.Descricao;
        }
        else
        {
            var apiarios = await _core.ListarApiariosAsync(authorization, ct);
            escopo = $"Todos os apiários ({apiarios.Count})";
        }

        // 2) Movimentações do período
        var movs = (await _core.ListarMovimentacoesAsync(
            authorization, filtro.ApiarioId, TipoDoRelatorio(filtro.Tipo), filtro.Inicio, filtro.Fim, ct)).ToList();

        var dados = new RelatorioDados
        {
            Tipo = filtro.Tipo,
            Titulo = Titulo(filtro.Tipo),
            Escopo = escopo,
            Inicio = filtro.Inicio,
            Fim = filtro.Fim,
            Movimentacoes = movs,
            Mensal = SerieMensal(movs, filtro.Inicio, filtro.Fim)
        };

        // 3) Indicadores do resumo (variam por tipo)
        var totalKg = movs.Sum(m => (decimal)m.QuantidadeKg);
        var totalValor = movs.Sum(m => (decimal)m.Valor);
        decimal SomaKg(TipoMovimento t) => movs.Where(m => m.Tipo == t).Sum(m => (decimal)m.QuantidadeKg);

        switch (filtro.Tipo)
        {
            case TipoRelatorio.Vendas:
                dados.Indicadores.Add(new("Receita total", Moeda(totalValor)));
                dados.Indicadores.Add(new("Mel vendido", Kg(totalKg)));
                dados.Indicadores.Add(new("Preço médio", totalKg > 0 ? $"{Moeda(totalValor / totalKg)}/kg" : "—"));
                dados.Indicadores.Add(new("Nº de vendas", movs.Count.ToString()));
                break;

            case TipoRelatorio.Perdas:
                // Taxa de perda = perdas / colheitas do mesmo período e escopo
                var colheitas = await _core.ListarMovimentacoesAsync(
                    authorization, filtro.ApiarioId, TipoMovimento.Colheita, filtro.Inicio, filtro.Fim, ct);
                var colhidoKg = colheitas.Sum(m => (decimal)m.QuantidadeKg);

                dados.Indicadores.Add(new("Mel perdido", Kg(totalKg)));
                dados.Indicadores.Add(new("Nº de registros", movs.Count.ToString()));
                dados.Indicadores.Add(new("Colhido no período", Kg(colhidoKg)));
                dados.Indicadores.Add(new("Taxa de perda", colhidoKg > 0 ? Percentual(totalKg / colhidoKg * 100) : "—"));
                break;

            case TipoRelatorio.Producao:
                dados.Indicadores.Add(new("Mel colhido", Kg(totalKg)));
                dados.Indicadores.Add(new("Nº de colheitas", movs.Count.ToString()));
                dados.Indicadores.Add(new("Média por colheita", movs.Count > 0 ? Kg(totalKg / movs.Count) : "—"));
                dados.Indicadores.Add(new("Colmeias que produziram",
                    movs.Where(m => m.ColmeiaId > 0).Select(m => m.ColmeiaId).Distinct().Count().ToString()));
                if (resumoApiario != null)
                {
                    dados.Indicadores.Add(new("Estoque atual", Kg((decimal)resumoApiario.EstoqueAtualKg)));
                    dados.Indicadores.Add(new("Colmeias ativas", resumoApiario.ColmeiasAtivas.ToString()));
                }
                break;

            case TipoRelatorio.Doacoes:
                dados.Indicadores.Add(new("Mel doado", Kg(totalKg)));
                dados.Indicadores.Add(new("Nº de doações", movs.Count.ToString()));
                break;

            case TipoRelatorio.Movimentacoes:
                dados.Indicadores.Add(new("Colheitas", Kg(SomaKg(TipoMovimento.Colheita))));
                dados.Indicadores.Add(new("Vendas", Kg(SomaKg(TipoMovimento.Venda))));
                dados.Indicadores.Add(new("Perdas", Kg(SomaKg(TipoMovimento.Perda))));
                dados.Indicadores.Add(new("Doações", Kg(SomaKg(TipoMovimento.Doacao))));
                dados.Indicadores.Add(new("Receita de vendas", Moeda(totalValor)));
                if (resumoApiario != null)
                    dados.Indicadores.Add(new("Estoque atual", Kg((decimal)resumoApiario.EstoqueAtualKg)));
                break;
        }

        return dados;
    }

    // -------------------------------------------------------------------------

    private static TipoMovimento TipoDoRelatorio(TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.Vendas => TipoMovimento.Venda,
        TipoRelatorio.Perdas => TipoMovimento.Perda,
        TipoRelatorio.Producao => TipoMovimento.Colheita,
        TipoRelatorio.Doacoes => TipoMovimento.Doacao,
        _ => TipoMovimento.Todos
    };

    private static string Titulo(TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.Vendas => "Relatório de Vendas",
        TipoRelatorio.Perdas => "Relatório de Perdas",
        TipoRelatorio.Producao => "Relatório de Produção",
        TipoRelatorio.Doacoes => "Relatório de Doações",
        _ => "Relatório de Movimentações"
    };

    /// <summary>
    /// Uma linha por mês do período (inclusive meses zerados, para o gráfico/tabela ficar contínuo).
    /// Períodos muito longos (> 36 meses) mostram só os meses com movimento.
    /// </summary>
    private static List<LinhaMensal> SerieMensal(List<Movimentacao> movs, DateOnly inicio, DateOnly fim)
    {
        var porMes = movs
            .Select(m => (Mov: m, Data: LerData(m.Data)))
            .GroupBy(x => (x.Data.Year, x.Data.Month))
            .ToDictionary(
                g => g.Key,
                g => new LinhaMensal(
                    g.Key.Year, g.Key.Month, g.Count(),
                    g.Sum(x => (decimal)x.Mov.QuantidadeKg),
                    g.Sum(x => (decimal)x.Mov.Valor)));

        var totalMeses = (fim.Year - inicio.Year) * 12 + fim.Month - inicio.Month + 1;
        if (totalMeses > 36)
            return porMes.Values.OrderBy(l => l.Ano).ThenBy(l => l.Mes).ToList();

        var linhas = new List<LinhaMensal>(totalMeses);
        var cursor = new DateOnly(inicio.Year, inicio.Month, 1);
        for (var i = 0; i < totalMeses; i++, cursor = cursor.AddMonths(1))
        {
            linhas.Add(porMes.TryGetValue((cursor.Year, cursor.Month), out var linha)
                ? linha
                : new LinhaMensal(cursor.Year, cursor.Month, 0, 0m, 0m));
        }
        return linhas;
    }
}
