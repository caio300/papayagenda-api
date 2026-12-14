using Microsoft.EntityFrameworkCore;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Api.Services;

public sealed class CobrancaExpiracaoBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<CobrancaExpiracaoBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30), timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var agoraUtc = timeProvider.GetUtcNow().UtcDateTime;
            var expirados = await context.Agendamentos
                .Where(a => a.Status == StatusAgendamento.Pendente
                            && a.PagamentoExpiraEmUtc.HasValue
                            && a.PagamentoExpiraEmUtc.Value <= agoraUtc)
                .ToListAsync(stoppingToken);

            if (expirados.Count == 0)
            {
                continue;
            }

            foreach (var agendamento in expirados)
            {
                agendamento.Status = StatusAgendamento.Cancelado;
                agendamento.StatusCobrancaPagamento = StatusCobranca.Expirada;
            }

            await context.SaveChangesAsync(stoppingToken);
            logger.LogInformation(
                "Expiradas {Quantidade} cobranças de sinal e liberados os respectivos horários.",
                expirados.Count);
        }
    }
}
