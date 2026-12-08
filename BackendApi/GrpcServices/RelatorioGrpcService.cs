using System.Globalization;
using System.Security.Claims;
using BackendApi.Data;
using BackendApi.Enums;
using Grpc.Core;
using HoneyFlow.Grpc.Relatorio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace BackendApi.GrpcServices
{
    /// <summary>
    /// Servidor gRPC do Core com consultas usadas pelo Report Service.
    /// Só leitura. Aplica a mesma validação de propriedade do REST:
    /// o usuário do JWT só enxerga os próprios apiários.
    /// </summary>
    [Authorize]
    public class RelatorioGrpcService : RelatorioCore.RelatorioCoreBase
    {
        private const string FormatoData = "yyyy-MM-dd";

        private readonly AppDbContext _context;
        private readonly ILogger<RelatorioGrpcService> _logger;

        public RelatorioGrpcService(AppDbContext context, ILogger<RelatorioGrpcService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public override async Task<ListarApiariosResponse> ListarApiarios(
            ListarApiariosRequest request, ServerCallContext context)
        {
            var userId = ObterUserId(context);

            var apiarios = await _context.Apiarios
                .AsNoTracking()
                .Where(a => a.User.Id == userId && a.DeletionDate == null)
                .OrderBy(a => a.Id)
                .Select(a => new ApiarioLinha(
                    a.Id,
                    a.Localizacao!.DescricaoLocal,
                    a.Localizacao!.Cidade,
                    a.Localizacao!.Estado,
                    a.Bioma,
                    a.TipoDeAbelha,
                    a.TipoDeMel,
                    a.Atividade))
                .ToListAsync(context.CancellationToken);

            var response = new ListarApiariosResponse();
            response.Apiarios.AddRange(apiarios.Select(ParaMensagem));

            _logger.LogInformation("[gRPC] ListarApiarios user={UserId} -> {Qtd}", userId, response.Apiarios.Count);
            return response;
        }

        public override async Task<ResumoApiarioResponse> ObterResumoApiario(
            ResumoApiarioRequest request, ServerCallContext context)
        {
            var userId = ObterUserId(context);

            var apiario = await _context.Apiarios
                .AsNoTracking()
                .Where(a => a.Id == request.ApiarioId && a.User.Id == userId && a.DeletionDate == null)
                .Select(a => new ApiarioLinha(
                    a.Id,
                    a.Localizacao!.DescricaoLocal,
                    a.Localizacao!.Cidade,
                    a.Localizacao!.Estado,
                    a.Bioma,
                    a.TipoDeAbelha,
                    a.TipoDeMel,
                    a.Atividade))
                .FirstOrDefaultAsync(context.CancellationToken);

            if (apiario == null)
                throw new RpcException(new Status(StatusCode.NotFound, "Apiário não encontrado."));

            var producao = await _context.ProducaoApiarios
                .AsNoTracking()
                .Where(p => p.Apiario.Id == apiario.Id && p.DeletionDate == null)
                .Select(p => new { p.TotalProduzidoKg, p.TotalVendido, p.EstoqueAtualKg })
                .FirstOrDefaultAsync(context.CancellationToken);

            var colmeiasAtivas = await _context.Colmeias
                .AsNoTracking()
                .CountAsync(c => c.Apiario.Id == apiario.Id
                                 && c.DeletionDate == null
                                 && c.Status == StatusAtividadeEnum.Ativada,
                            context.CancellationToken);

            return new ResumoApiarioResponse
            {
                Apiario = ParaMensagem(apiario),
                TotalProduzidoKg = (double)(producao?.TotalProduzidoKg ?? 0m),
                TotalVendidoValor = (double)(producao?.TotalVendido ?? 0m),
                EstoqueAtualKg = (double)(producao?.EstoqueAtualKg ?? 0m),
                ColmeiasAtivas = colmeiasAtivas
            };
        }

        public override async Task<ListarMovimentacoesResponse> ListarMovimentacoes(
            ListarMovimentacoesRequest request, ServerCallContext context)
        {
            var userId = ObterUserId(context);
            var inicio = LerData(request.DataInicio, nameof(request.DataInicio));
            var fim = LerData(request.DataFim, nameof(request.DataFim));

            var query = _context.MovimentacaoMel
                .AsNoTracking()
                .Where(m => m.Apiario.User.Id == userId
                            && m.Apiario.DeletionDate == null
                            && m.DeletionDate == null);

            if (request.ApiarioId > 0)
                query = query.Where(m => m.Apiario.Id == request.ApiarioId);

            if (request.Tipo != TipoMovimento.Todos)
            {
                var tipo = (TipoMovimentoMelEnum)(int)request.Tipo;
                query = query.Where(m => m.Tipo == tipo);
            }

            if (inicio.HasValue) query = query.Where(m => m.Data >= inicio.Value);
            if (fim.HasValue) query = query.Where(m => m.Data <= fim.Value);

            var dados = await query
                .OrderBy(m => m.Data)
                .ThenBy(m => m.Id)
                .Select(m => new
                {
                    m.Id,
                    ApiarioId = m.Apiario.Id,
                    DescricaoLocal = m.Apiario.Localizacao!.DescricaoLocal,
                    m.Tipo,
                    m.QuantidadeKg,
                    m.Valor,
                    m.Data,
                    m.Observacao,
                    ColmeiaId = m.RetiradoDaColmeia != null ? m.RetiradoDaColmeia.Id : 0
                })
                .ToListAsync(context.CancellationToken);

            var response = new ListarMovimentacoesResponse();
            response.Movimentacoes.AddRange(dados.Select(m => new Movimentacao
            {
                Id = m.Id,
                ApiarioId = m.ApiarioId,
                ApiarioDescricao = Descrever(m.ApiarioId, m.DescricaoLocal),
                Tipo = (TipoMovimento)(int)m.Tipo,
                QuantidadeKg = (double)m.QuantidadeKg,
                Valor = (double)m.Valor,
                Data = m.Data.ToString(FormatoData, CultureInfo.InvariantCulture),
                Observacao = m.Observacao ?? string.Empty,
                ColmeiaId = m.ColmeiaId
            }));

            _logger.LogInformation(
                "[gRPC] ListarMovimentacoes user={UserId} apiario={ApiarioId} tipo={Tipo} -> {Qtd}",
                userId, request.ApiarioId, request.Tipo, response.Movimentacoes.Count);
            return response;
        }

        // ---------------------------------------------------------------------

        private static int ObterUserId(ServerCallContext context)
        {
            var claim = context.GetHttpContext().User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(claim, out var userId))
                throw new RpcException(new Status(StatusCode.Unauthenticated, "Token sem identificação do usuário."));
            return userId;
        }

        private static DateOnly? LerData(string valor, string campo)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;

            if (DateOnly.TryParseExact(valor, FormatoData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
                return data;

            throw new RpcException(new Status(StatusCode.InvalidArgument, $"{campo} deve estar no formato {FormatoData}."));
        }

        // Linha "achatada" do apiário (evita projetar o tipo owned Localizacao inteiro)
        private sealed record ApiarioLinha(
            int Id,
            string? DescricaoLocal,
            string? Cidade,
            string? Estado,
            string Bioma,
            string TipoDeAbelha,
            string TipoDeMel,
            StatusAtividadeEnum Atividade);

        private static Apiario ParaMensagem(ApiarioLinha a) => new()
        {
            Id = a.Id,
            Descricao = Descrever(a.Id, a.DescricaoLocal),
            Cidade = a.Cidade ?? string.Empty,
            Estado = a.Estado ?? string.Empty,
            Bioma = a.Bioma,
            TipoDeAbelha = a.TipoDeAbelha,
            TipoDeMel = a.TipoDeMel,
            Ativo = a.Atividade == StatusAtividadeEnum.Ativada
        };

        private static string Descrever(int id, string? descricaoLocal) =>
            string.IsNullOrWhiteSpace(descricaoLocal) ? $"Apiário #{id}" : descricaoLocal;
    }
}
