using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.Interfaces;

namespace PapayAgenda.Api.Services;

public sealed class CobrancaExpiracaoBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<CobrancaExpiracaoBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30), timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await ProcessarTickAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (DbUpdateConcurrencyException exception)
                {
                    logger.LogWarning(
                        exception,
                        "Conflito de concorrência ao expirar cobranças. O próximo ciclo tentará novamente.");
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        exception,
                        "Erro ao expirar cobranças pendentes. O serviço tentará novamente no próximo ciclo.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task ProcessarTickAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var pagamentoService = scope.ServiceProvider.GetRequiredService<IPagamentoService>();
        var quantidadeExpirada = await pagamentoService.ExpirarCobrancasVencidasAsync(cancellationToken);
        if (quantidadeExpirada == 0)
        {
            return;
        }

        logger.LogInformation(
            "Expiradas {Quantidade} cobranças de sinal e liberados os respectivos horários.",
            quantidadeExpirada);
    }
}
