using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Application.Services;

public sealed class PagamentoService(
    AppDbContext context,
    IPagamentoGateway gateway,
    TimeProvider timeProvider) : IPagamentoService
{
    public static readonly TimeSpan PrazoExpiracaoSinal = TimeSpan.FromMinutes(5);

    public async Task<CobrancaPagamento> CriarCobrancaSinalAsync(
        int agendamentoId,
        CancellationToken cancellationToken = default)
    {
        var agendamento = await context.Agendamentos
            .Include(a => a.Estabelecimento)
            .FirstOrDefaultAsync(a => a.Id == agendamentoId, cancellationToken)
            ?? throw new KeyNotFoundException($"O agendamento {agendamentoId} não foi encontrado.");

        if (agendamento.Status != StatusAgendamento.Pendente)
        {
            throw new InvalidOperationException("Só é possível cobrar sinal de um agendamento pendente.");
        }

        if (!string.IsNullOrWhiteSpace(agendamento.CobrancaExternaId))
        {
            throw new InvalidOperationException("O agendamento já possui uma cobrança de sinal.");
        }

        var percentual = agendamento.Estabelecimento?.PercentualSinal;
        agendamento.ValorSinal = CalculoSinal.Calcular(agendamento.ValorTotal, percentual);
        if (agendamento.ValorSinal <= 0)
        {
            throw new InvalidOperationException("O valor do sinal deve ser maior que zero para criar uma cobrança.");
        }

        var cobranca = await gateway.CriarCobrancaSinalAsync(
            new DadosCobrancaSinal(
                agendamento.Id,
                agendamento.EstabelecimentoId,
                agendamento.Estabelecimento?.Nome ?? string.Empty,
                agendamento.ClienteNome),
            agendamento.ValorSinal,
            PrazoExpiracaoSinal,
            cancellationToken);

        agendamento.CobrancaExternaId = cobranca.IdentificadorExterno;
        agendamento.StatusCobrancaPagamento = cobranca.Status;
        agendamento.PagamentoExpiraEmUtc = cobranca.ExpiraEm.UtcDateTime;
        await context.SaveChangesAsync(cancellationToken);

        return cobranca;
    }

    public async Task<CobrancaPagamento?> ConsultarCobrancaAsync(
        int agendamentoId,
        CancellationToken cancellationToken = default)
    {
        var agendamento = await context.Agendamentos
            .FirstOrDefaultAsync(a => a.Id == agendamentoId, cancellationToken)
            ?? throw new KeyNotFoundException($"O agendamento {agendamentoId} não foi encontrado.");

        if (string.IsNullOrWhiteSpace(agendamento.CobrancaExternaId))
        {
            return null;
        }

        var cobranca = await gateway.ConsultarCobrancaAsync(
            agendamento.CobrancaExternaId,
            cancellationToken);
        if (cobranca is not null)
        {
            await AplicarStatusAsync(agendamento, cobranca.Status, cancellationToken);
        }

        return cobranca;
    }

    public async Task<ResultadoWebhookPagamento> ProcessarWebhookAsync(
        string identificadorExterno,
        StatusCobranca evento,
        string identificadorEvento,
        CancellationToken cancellationToken = default)
    {
        var agendamento = await context.Agendamentos
            .FirstOrDefaultAsync(
                a => a.CobrancaExternaId == identificadorExterno,
                cancellationToken)
            ?? throw new KeyNotFoundException(
                $"O agendamento da cobrança '{identificadorExterno}' não foi encontrado.");

        var resultado = await gateway.ProcessarWebhookAsync(
            identificadorExterno,
            evento,
            identificadorEvento,
            cancellationToken);

        if (!resultado.EventoDuplicado)
        {
            await AplicarStatusAsync(agendamento, resultado.StatusAtual, cancellationToken);
        }

        return resultado;
    }

    private async Task AplicarStatusAsync(
        Agendamento agendamento,
        StatusCobranca status,
        CancellationToken cancellationToken)
    {
        agendamento.StatusCobrancaPagamento = status;

        if (agendamento.Status == StatusAgendamento.Pendente)
        {
            if (status == StatusCobranca.Aprovada)
            {
                agendamento.Status = StatusAgendamento.Confirmado;
            }
            else if (status is StatusCobranca.Expirada or StatusCobranca.Cancelada or StatusCobranca.Recusada)
            {
                agendamento.Status = StatusAgendamento.Cancelado;
            }
        }

        if (agendamento.Status == StatusAgendamento.Pendente &&
            agendamento.PagamentoExpiraEmUtc <= timeProvider.GetUtcNow().UtcDateTime)
        {
            agendamento.StatusCobrancaPagamento = StatusCobranca.Expirada;
            agendamento.Status = StatusAgendamento.Cancelado;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
