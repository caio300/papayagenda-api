using PapayAgenda.Domain.Enums;

namespace PapayAgenda.Application.Interfaces;

public interface IPagamentoGateway
{
    Task<CobrancaPagamento> CriarCobrancaSinalAsync(
        DadosCobrancaSinal dados,
        decimal valorSinal,
        TimeSpan prazoExpiracao,
        CancellationToken cancellationToken = default);

    Task<CobrancaPagamento?> ConsultarCobrancaAsync(
        string identificadorExterno,
        CancellationToken cancellationToken = default);

    Task<ResultadoWebhookPagamento> ProcessarWebhookAsync(
        string identificadorExterno,
        StatusCobranca evento,
        string identificadorEvento,
        CancellationToken cancellationToken = default);
}

public sealed record DadosCobrancaSinal(
    int AgendamentoId,
    int EstabelecimentoId,
    string NomeEstabelecimento,
    string NomeCliente);

public sealed record CobrancaPagamento(
    string IdentificadorExterno,
    StatusCobranca Status,
    decimal Valor,
    DateTimeOffset CriadaEm,
    DateTimeOffset ExpiraEm,
    string LinkPagamento,
    string CodigoPagamento);

public sealed record ResultadoWebhookPagamento(
    StatusCobranca StatusAtual,
    bool EventoDuplicado,
    bool EventoIgnorado);
