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

    public async Task<int> ExpirarCobrancasVencidasAsync(
        CancellationToken cancellationToken = default)
    {
        var agoraUtc = timeProvider.GetUtcNow().UtcDateTime;
        var expirados = await context.Agendamentos
            .Where(a => a.Status == StatusAgendamento.Pendente
                        && a.PagamentoExpiraEmUtc.HasValue
                        && a.PagamentoExpiraEmUtc.Value <= agoraUtc)
            .ToListAsync(cancellationToken);

        if (expirados.Count == 0)
        {
            return 0;
        }

        foreach (var agendamento in expirados)
        {
            agendamento.Status = StatusAgendamento.Cancelado;
            agendamento.StatusCobrancaPagamento = StatusCobranca.Expirada;
        }

        await context.SaveChangesAsync(cancellationToken);
        return expirados.Count;
    }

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

        var criadaEm = timeProvider.GetUtcNow();
        var expiraEm = criadaEm.Add(PrazoExpiracaoSinal);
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
        agendamento.PagamentoExpiraEmUtc = expiraEm.UtcDateTime;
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
            var statusEfetivo = await AplicarStatusAsync(
                agendamento,
                cobranca.Status,
                cancellationToken);
            return cobranca with { Status = statusEfetivo };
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

        if (resultado.EventoDuplicado)
        {
            return resultado with
            {
                StatusAtual = agendamento.StatusCobrancaPagamento ?? resultado.StatusAtual
            };
        }

        var statusEfetivo = await AplicarStatusAsync(
            agendamento,
            resultado.StatusAtual,
            cancellationToken);

        return statusEfetivo == resultado.StatusAtual
            ? resultado
            : resultado with { StatusAtual = statusEfetivo, EventoIgnorado = true };
    }

    private async Task<StatusCobranca> AplicarStatusAsync(
        Agendamento agendamento,
        StatusCobranca status,
        CancellationToken cancellationToken)
    {
        var statusAgendamentoOriginal = agendamento.Status;
        var statusCobrancaOriginal = agendamento.StatusCobrancaPagamento;
        var agoraUtc = timeProvider.GetUtcNow().UtcDateTime;
        var expirouPeloTempo = agendamento.PagamentoExpiraEmUtc.HasValue &&
            agendamento.PagamentoExpiraEmUtc.Value <= agoraUtc;

        var statusEfetivo = statusCobrancaOriginal switch
        {
            StatusCobranca.Expirada => StatusCobranca.Expirada,
            StatusCobranca.Cancelada => StatusCobranca.Cancelada,
            StatusCobranca.Recusada => StatusCobranca.Recusada,
            StatusCobranca.Aprovada => StatusCobranca.Aprovada,
            _ when expirouPeloTempo => StatusCobranca.Expirada,
            _ when agendamento.Status == StatusAgendamento.Cancelado &&
                   status == StatusCobranca.Aprovada =>
                statusCobrancaOriginal ?? StatusCobranca.Pendente,
            _ => status
        };

        agendamento.StatusCobrancaPagamento = statusEfetivo;

        if (statusEfetivo is StatusCobranca.Expirada or StatusCobranca.Cancelada or StatusCobranca.Recusada)
        {
            if (agendamento.Status is StatusAgendamento.Pendente or StatusAgendamento.Confirmado)
            {
                agendamento.Status = StatusAgendamento.Cancelado;
            }
        }
        else if (agendamento.Status == StatusAgendamento.Pendente)
        {
            if (statusEfetivo == StatusCobranca.Aprovada)
            {
                agendamento.Status = StatusAgendamento.Confirmado;
            }
        }

        if (statusAgendamentoOriginal != agendamento.Status ||
            statusCobrancaOriginal != agendamento.StatusCobrancaPagamento)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return statusEfetivo;
    }
}
