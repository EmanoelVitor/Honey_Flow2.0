using System.Globalization;
using Grpc.Core;
using HoneyFlow.Grpc.Relatorio;

namespace ReportService.Services;

/// <summary>
/// Fachada sobre o cliente gRPC gerado a partir do relatorio.proto.
/// Repassa o JWT do usuário no metadata "authorization": quem valida o token
/// e aplica a regra de "só os seus apiários" é o Core.
/// </summary>
public class CoreGrpcClient
{
    private readonly RelatorioCore.RelatorioCoreClient _client;
    private readonly TimeSpan _timeout;

    public CoreGrpcClient(RelatorioCore.RelatorioCoreClient client, IConfiguration config)
    {
        _client = client;
        _timeout = TimeSpan.FromSeconds(config.GetValue("Core:TimeoutSegundos", 15));
    }

    public async Task<IReadOnlyList<Apiario>> ListarApiariosAsync(string authorization, CancellationToken ct)
    {
        var resposta = await _client.ListarApiariosAsync(new ListarApiariosRequest(), Opcoes(authorization, ct));
        return resposta.Apiarios;
    }

    public async Task<ResumoApiarioResponse> ObterResumoAsync(string authorization, int apiarioId, CancellationToken ct)
    {
        return await _client.ObterResumoApiarioAsync(
            new ResumoApiarioRequest { ApiarioId = apiarioId }, Opcoes(authorization, ct));
    }

    public async Task<IReadOnlyList<Movimentacao>> ListarMovimentacoesAsync(
        string authorization, int apiarioId, TipoMovimento tipo, DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        var request = new ListarMovimentacoesRequest
        {
            ApiarioId = apiarioId,
            Tipo = tipo,
            DataInicio = inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DataFim = fim.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };

        var resposta = await _client.ListarMovimentacoesAsync(request, Opcoes(authorization, ct));
        return resposta.Movimentacoes;
    }

    private CallOptions Opcoes(string authorization, CancellationToken ct) =>
        new(
            headers: new Metadata { { "authorization", authorization } },
            deadline: DateTime.UtcNow.Add(_timeout),
            cancellationToken: ct);
}
