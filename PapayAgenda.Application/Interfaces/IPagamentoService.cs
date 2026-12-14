using PapayAgenda.Domain.Enums;

namespace PapayAgenda.Application.Interfaces;

public interface IPagamentoService
{
    Task<int> ExpirarCobrancasVencidasAsync(CancellationToken cancellationToken = default);

    Task<CobrancaPagamento> CriarCobrancaSinalAsync(
        int agendamentoId,
        CancellationToken cancellationToken = default);

    Task<CobrancaPagamento?> ConsultarCobrancaAsync(
        int agendamentoId,
        CancellationToken cancellationToken = default);

    Task<ResultadoWebhookPagamento> ProcessarWebhookAsync(
        string identificadorExterno,
        StatusCobranca evento,
        string identificadorEvento,
        CancellationToken cancellationToken = default);
}
