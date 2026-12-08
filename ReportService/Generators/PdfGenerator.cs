using HoneyFlow.Grpc.Relatorio;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ReportService.Models;
using static ReportService.Services.Formatacao;

namespace ReportService.Generators;

/// <summary>Gera o PDF do relatório com QuestPDF (layout em código, sem template HTML).</summary>
public static class PdfGenerator
{
    // Paleta do Honey Flow (mesmo amarelo dos gráficos do frontend)
    private const string Mel = "#FFBD59";
    private const string MelEscuro = "#8A5A00";
    private const string MelClaro = "#FFF6E5";
    private const string Borda = "#E5E7EB";
    private const string TextoSuave = "#6B7280";

    public static byte[] Gerar(RelatorioDados dados)
    {
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(t => t.FontSize(9.5f).FontColor("#1F2937"));

                page.Header().Element(c => Cabecalho(c, dados));
                page.Content().PaddingTop(14).Element(c => Conteudo(c, dados));
                page.Footer().Element(c => Rodape(c, dados));
            });
        }).GeneratePdf();
    }

    // -------------------------------------------------------------------------

    private static void Cabecalho(IContainer container, RelatorioDados dados)
    {
        container.BorderBottom(2).BorderColor(Mel).PaddingBottom(8).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("Honey Flow").FontSize(11).SemiBold().FontColor(MelEscuro);
                col.Item().Text(dados.Titulo).FontSize(18).Bold();
                col.Item().Text(dados.Escopo).FontColor(TextoSuave);
            });

            row.ConstantItem(170).AlignRight().AlignBottom().Column(col =>
            {
                col.Item().AlignRight().Text(t =>
                {
                    t.Span("Período: ").SemiBold();
                    t.Span($"{Data(dados.Inicio)} a {Data(dados.Fim)}");
                });
                col.Item().AlignRight().Text($"{dados.Movimentacoes.Count} registro(s)").FontColor(TextoSuave);
            });
        });
    }

    private static void Conteudo(IContainer container, RelatorioDados dados)
    {
        container.Column(col =>
        {
            col.Spacing(16);

            col.Item().Element(c => Indicadores(c, dados.Indicadores));

            if (dados.Movimentacoes.Count == 0)
            {
                col.Item().Background(MelClaro).Padding(16).AlignCenter()
                    .Text("Nenhuma movimentação encontrada para os filtros escolhidos.").FontColor(MelEscuro);
                return;
            }

            col.Item().Element(c => Titulo(c, "Resumo mensal"));
            col.Item().Element(c => TabelaMensal(c, dados));

            col.Item().Element(c => Titulo(c, "Detalhamento"));
            col.Item().Element(c => TabelaDetalhe(c, dados));
        });
    }

    private static void Titulo(IContainer container, string texto) =>
        container.Text(texto).FontSize(12).SemiBold().FontColor(MelEscuro);

    // 3 indicadores por linha, em "cartões"
    private static void Indicadores(IContainer container, List<Indicador> indicadores)
    {
        const int porLinha = 3;
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                for (var i = 0; i < porLinha; i++) c.RelativeColumn();
            });

            foreach (var ind in indicadores)
            {
                table.Cell().Padding(3).Border(1).BorderColor(Borda).Background(MelClaro).Padding(8).Column(c =>
                {
                    c.Item().Text(ind.Rotulo).FontSize(8.5f).FontColor(TextoSuave);
                    c.Item().Text(ind.Valor).FontSize(13).Bold();
                });
            }
        });
    }

    private static void TabelaMensal(IContainer container, RelatorioDados dados)
    {
        var maiorKg = dados.Mensal.Count == 0 ? 0m : dados.Mensal.Max(l => l.QuantidadeKg);

        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2);     // mês
                c.ConstantColumn(60);    // registros
                c.ConstantColumn(80);    // kg
                if (dados.MostrarValor) c.ConstantColumn(90);
                c.RelativeColumn(2);     // barra
            });

            table.Header(h =>
            {
                h.Cell().Element(CelCabecalho).Text("Mês");
                h.Cell().Element(CelCabecalho).AlignRight().Text("Registros");
                h.Cell().Element(CelCabecalho).AlignRight().Text("Quantidade");
                if (dados.MostrarValor) h.Cell().Element(CelCabecalho).AlignRight().Text("Valor");
                h.Cell().Element(CelCabecalho).Text("");
            });

            foreach (var l in dados.Mensal)
            {
                table.Cell().Element(Cel).Text(MesAno(l.Ano, l.Mes));
                table.Cell().Element(Cel).AlignRight().Text(l.Registros.ToString());
                table.Cell().Element(Cel).AlignRight().Text(Kg(l.QuantidadeKg));
                if (dados.MostrarValor) table.Cell().Element(Cel).AlignRight().Text(Moeda(l.Valor));

                // Barrinha proporcional à quantidade do mês (mini gráfico)
                var largura = maiorKg > 0 ? (float)(l.QuantidadeKg / maiorKg) * 110f : 0f;
                var barra = table.Cell().Element(Cel).AlignMiddle();
                if (largura >= 1) barra.Width(largura).Height(7).Background(Mel);
            }

            // Linha de total
            table.Cell().Element(CelTotal).Text("Total").Bold();
            table.Cell().Element(CelTotal).AlignRight().Text(dados.Mensal.Sum(l => l.Registros).ToString()).Bold();
            table.Cell().Element(CelTotal).AlignRight().Text(Kg(dados.Mensal.Sum(l => l.QuantidadeKg))).Bold();
            if (dados.MostrarValor)
                table.Cell().Element(CelTotal).AlignRight().Text(Moeda(dados.Mensal.Sum(l => l.Valor))).Bold();
            table.Cell().Element(CelTotal).Text("");
        });
    }

    private static void TabelaDetalhe(IContainer container, RelatorioDados dados)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(62);                        // data
                if (dados.MostrarTipo) c.ConstantColumn(55);  // tipo
                c.RelativeColumn(3);                         // apiário
                c.ConstantColumn(70);                        // kg
                if (dados.MostrarValor) c.ConstantColumn(75);
                if (dados.MostrarColmeia) c.ConstantColumn(48);
                c.RelativeColumn(3);                         // observação
            });

            table.Header(h =>
            {
                h.Cell().Element(CelCabecalho).Text("Data");
                if (dados.MostrarTipo) h.Cell().Element(CelCabecalho).Text("Tipo");
                h.Cell().Element(CelCabecalho).Text("Apiário");
                h.Cell().Element(CelCabecalho).AlignRight().Text("Quantidade");
                if (dados.MostrarValor) h.Cell().Element(CelCabecalho).AlignRight().Text("Valor");
                if (dados.MostrarColmeia) h.Cell().Element(CelCabecalho).AlignCenter().Text("Colmeia");
                h.Cell().Element(CelCabecalho).Text("Observação");
            });

            foreach (var m in dados.Movimentacoes)
            {
                table.Cell().Element(Cel).Text(Data(LerData(m.Data)));
                if (dados.MostrarTipo) table.Cell().Element(Cel).Text(Tipo(m.Tipo));
                table.Cell().Element(Cel).Text(m.ApiarioDescricao);
                table.Cell().Element(Cel).AlignRight().Text(Kg((decimal)m.QuantidadeKg));
                if (dados.MostrarValor)
                    table.Cell().Element(Cel).AlignRight().Text(m.Tipo == TipoMovimento.Venda ? Moeda((decimal)m.Valor) : "—");
                if (dados.MostrarColmeia)
                    table.Cell().Element(Cel).AlignCenter().Text(m.ColmeiaId > 0 ? $"#{m.ColmeiaId}" : "—");
                table.Cell().Element(Cel).Text(string.IsNullOrWhiteSpace(m.Observacao) ? "—" : m.Observacao)
                    .FontColor(TextoSuave);
            }
        });
    }

    private static void Rodape(IContainer container, RelatorioDados dados)
    {
        container.BorderTop(1).BorderColor(Borda).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text($"Gerado em {DataHora(dados.GeradoEm)} pelo Report Service")
                .FontSize(8).FontColor(TextoSuave);
            row.RelativeItem().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8).FontColor(TextoSuave));
                t.Span("Página ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });
        });
    }

    // Estilos de célula ------------------------------------------------------

    private static IContainer CelCabecalho(IContainer c) =>
        c.Background(Mel).PaddingVertical(5).PaddingHorizontal(6).DefaultTextStyle(t => t.SemiBold().FontSize(9));

    private static IContainer Cel(IContainer c) =>
        c.BorderBottom(1).BorderColor(Borda).PaddingVertical(4).PaddingHorizontal(6);

    private static IContainer CelTotal(IContainer c) =>
        c.Background(MelClaro).PaddingVertical(5).PaddingHorizontal(6);
}
