using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Application.Services;

public sealed class ResumoFinanceiroService(
    AppDbContext context,
    TimeProvider timeProvider) : IResumoFinanceiroService
{
    private const decimal SemPercentual = 0m;

    public async Task<ResumoFinanceiroDto?> ObterResumoAsync(
        int estabelecimentoId,
        int estabelecimentoIdSolicitante,
        string granularidade,
        DateOnly? dataReferencia,
        CancellationToken cancellationToken = default)
    {
        var estabelecimento = await context.Estabelecimentos
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == estabelecimentoId, cancellationToken);

        if (estabelecimento is null)
        {
            return null;
        }

        if (estabelecimentoId != estabelecimentoIdSolicitante)
        {
            throw new UnauthorizedAccessException(
                "O usuário não tem permissão para consultar o financeiro deste estabelecimento.");
        }

        var referencia = dataReferencia ?? DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var (inicio, fimExclusivo) = CalcularPeriodo(granularidade, referencia);
        var (inicioAnterior, fimAnterior) = CalcularPeriodoAnterior(inicio, granularidade);
        var inicioDateTime = inicio.ToDateTime(TimeOnly.MinValue);
        var fimDateTime = fimExclusivo.ToDateTime(TimeOnly.MinValue);
        var agoraUtc = timeProvider.GetUtcNow().UtcDateTime;
        var regraElegibilidadeReceita = CriarRegraElegibilidadeReceita(agoraUtc);
        var agendamentoElegivelComoReceita = regraElegibilidadeReceita.Compile();

        var agendamentos = await context.Agendamentos
            .AsNoTracking()
            .Include(a => a.Servicos)
            .Where(a => a.EstabelecimentoId == estabelecimentoId
                        && a.DataHoraInicio >= inicioDateTime
                        && a.DataHoraInicio < fimDateTime)
            .OrderByDescending(a => a.DataHoraInicio)
            .ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken);

        var realizados = agendamentos.Where(agendamentoElegivelComoReceita).ToList();
        var receitaPeriodo = realizados.Sum(a => a.ValorTotal);
        var receitaAnterior = await ObterReceitaAsync(
            estabelecimentoId,
            inicioAnterior,
            fimAnterior,
            regraElegibilidadeReceita,
            cancellationToken);
        var inicioMes = new DateOnly(referencia.Year, referencia.Month, 1);
        var fimMes = inicioMes.AddMonths(1);
        var receitaMes = await ObterReceitaAsync(
            estabelecimentoId,
            inicioMes,
            fimMes,
            regraElegibilidadeReceita,
            cancellationToken);

        var metaMensal = estabelecimento.MetaMensal;
        var restanteMeta = metaMensal is > 0
            ? Math.Max(0m, metaMensal.Value - receitaMes)
            : 0m;
        var percentualMeta = metaMensal is > 0
            ? receitaMes / metaMensal.Value * 100m
            : SemPercentual;
        var diasAtivos = realizados
            .Select(a => DateOnly.FromDateTime(a.DataHoraInicio))
            .Distinct()
            .Count();
        var clientes = realizados
            .GroupBy(ChaveCliente, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var atividades = agendamentos
            .Select(a => new AtividadeFinanceiraDto(
                new DateTimeOffset(DateTime.SpecifyKind(a.DataHoraInicio, DateTimeKind.Utc)),
                a.ClienteNome,
                string.Join(", ", a.Servicos
                    .OrderBy(s => s.OrdemExibicao)
                    .Select(s => s.Nome)),
                a.ValorTotal,
                a.Status.ToString()))
            .ToList();

        const decimal custosOuGastos = 0m;
        var lucro = receitaPeriodo - custosOuGastos;

        return new ResumoFinanceiroDto(
            estabelecimentoId,
            NormalizarGranularidade(granularidade),
            inicio,
            fimExclusivo.AddDays(-1),
            receitaPeriodo,
            receitaAnterior,
            CalcularVariacao(receitaPeriodo, receitaAnterior),
            custosOuGastos,
            lucro,
            receitaPeriodo == 0 ? SemPercentual : lucro / receitaPeriodo * 100m,
            metaMensal,
            restanteMeta,
            percentualMeta,
            diasAtivos,
            fimExclusivo.DayNumber - inicio.DayNumber,
            clientes.Count,
            clientes.Count(c => c.Count() > 1),
            atividades);
    }

    private async Task<decimal> ObterReceitaAsync(
        int estabelecimentoId,
        DateOnly inicio,
        DateOnly fimExclusivo,
        Expression<Func<Agendamento, bool>> regraElegibilidadeReceita,
        CancellationToken cancellationToken)
    {
        var inicioDateTime = inicio.ToDateTime(TimeOnly.MinValue);
        var fimDateTime = fimExclusivo.ToDateTime(TimeOnly.MinValue);

        var receita = await context.Agendamentos
            .AsNoTracking()
            .Where(a => a.EstabelecimentoId == estabelecimentoId
                        && a.DataHoraInicio >= inicioDateTime
                        && a.DataHoraInicio < fimDateTime)
            .Where(regraElegibilidadeReceita)
            .Select(a => (decimal?)a.ValorTotal)
            .SumAsync(cancellationToken);

        return receita ?? 0m;
    }

    private static Expression<Func<Agendamento, bool>> CriarRegraElegibilidadeReceita(
        DateTime agoraUtc) =>
        agendamento =>
            (agendamento.Status == StatusAgendamento.Confirmado ||
             agendamento.Status == StatusAgendamento.Concluido) &&
            agendamento.StatusCobrancaPagamento != StatusCobranca.Expirada &&
            agendamento.StatusCobrancaPagamento != StatusCobranca.Cancelada &&
            agendamento.StatusCobrancaPagamento != StatusCobranca.Recusada &&
            !(agendamento.StatusCobrancaPagamento == StatusCobranca.Pendente &&
              agendamento.PagamentoExpiraEmUtc.HasValue &&
              agendamento.PagamentoExpiraEmUtc.Value <= agoraUtc);

    private static string ChaveCliente(Agendamento agendamento)
    {
        var telefone = string.IsNullOrWhiteSpace(agendamento.ClienteTelefone)
            ? string.Empty
            : new string(agendamento.ClienteTelefone.Where(char.IsDigit).ToArray());

        return telefone.Length > 0
            ? telefone
            : agendamento.ClienteNome.Trim();
    }

    private static decimal CalcularVariacao(decimal atual, decimal anterior) =>
        anterior == 0m ? SemPercentual : (atual - anterior) / anterior * 100m;

    private static (DateOnly Inicio, DateOnly FimExclusivo) CalcularPeriodo(
        string granularidade,
        DateOnly referencia)
    {
        return NormalizarGranularidade(granularidade) switch
        {
            "dia" => (referencia, referencia.AddDays(1)),
            "semana" => CalcularSemana(referencia),
            "mes" => CalcularMes(referencia),
            "ano" => (
                new DateOnly(referencia.Year, 1, 1),
                new DateOnly(referencia.Year + 1, 1, 1)),
            _ => throw new ArgumentException("A granularidade deve ser dia, semana, mes ou ano.", nameof(granularidade))
        };
    }

    private static (DateOnly Inicio, DateOnly FimExclusivo) CalcularPeriodoAnterior(
        DateOnly inicio,
        string granularidade)
    {
        return NormalizarGranularidade(granularidade) switch
        {
            "dia" => (inicio.AddDays(-1), inicio),
            "semana" => (inicio.AddDays(-7), inicio),
            "mes" => (inicio.AddMonths(-1), inicio),
            "ano" => (inicio.AddYears(-1), inicio),
            _ => throw new ArgumentException("A granularidade deve ser dia, semana, mes ou ano.", nameof(granularidade))
        };
    }

    private static (DateOnly Inicio, DateOnly FimExclusivo) CalcularSemana(DateOnly referencia)
    {
        var diasDesdeSegunda = ((int)referencia.DayOfWeek + 6) % 7;
        var inicio = referencia.AddDays(-diasDesdeSegunda);
        return (inicio, inicio.AddDays(7));
    }

    private static (DateOnly Inicio, DateOnly FimExclusivo) CalcularMes(DateOnly referencia)
    {
        var inicio = new DateOnly(referencia.Year, referencia.Month, 1);
        return (inicio, inicio.AddMonths(1));
    }

    private static string NormalizarGranularidade(string granularidade)
    {
        var normalizada = granularidade.Trim().ToLowerInvariant();
        if (normalizada is not ("dia" or "semana" or "mes" or "ano"))
        {
            throw new ArgumentException("A granularidade deve ser dia, semana, mes ou ano.", nameof(granularidade));
        }

        return normalizada;
    }
}
