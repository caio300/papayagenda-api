using System.Collections.Concurrent;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Enums;

namespace PapayAgenda.Application.Services;

public sealed class MockPagamentoGateway(TimeProvider timeProvider) : IPagamentoGateway
{
    private readonly ConcurrentDictionary<string, CobrancaSimulada> _cobrancas = new();
    private readonly ConcurrentDictionary<string, byte> _eventosProcessados = new();

    public Task<CobrancaPagamento> CriarCobrancaSinalAsync(
        DadosCobrancaSinal dados,
        decimal valorSinal,
        TimeSpan prazoExpiracao,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(dados);
        if (valorSinal <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valorSinal), "O valor do sinal deve ser maior que zero.");
        }

        if (prazoExpiracao <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(prazoExpiracao), "O prazo de expiração deve ser positivo.");
        }

        var criadaEm = timeProvider.GetUtcNow();
        var identificador = $"mock_{Guid.NewGuid():N}";
        var cobranca = new CobrancaPagamento(
            identificador,
            StatusCobranca.Pendente,
            valorSinal,
            criadaEm,
            criadaEm.Add(prazoExpiracao),
            $"https://pagamento.mock/checkout/{identificador}",
            $"PAPAY-MOCK-{Guid.NewGuid():N}");

        if (!_cobrancas.TryAdd(identificador, new CobrancaSimulada(cobranca)))
        {
            throw new InvalidOperationException("Não foi possível registrar a cobrança simulada.");
        }

        return Task.FromResult(cobranca);
    }

    public Task<CobrancaPagamento?> ConsultarCobrancaAsync(
        string identificadorExterno,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_cobrancas.TryGetValue(identificadorExterno, out var registro))
        {
            return Task.FromResult<CobrancaPagamento?>(null);
        }

        lock (registro)
        {
            ExpirarSeNecessario(registro);
            return Task.FromResult<CobrancaPagamento?>(registro.Cobranca);
        }
    }

    public Task<ResultadoWebhookPagamento> ProcessarWebhookAsync(
        string identificadorExterno,
        StatusCobranca evento,
        string identificadorEvento,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(identificadorEvento))
        {
            throw new ArgumentException("O identificador do evento é obrigatório.", nameof(identificadorEvento));
        }

        if (!Enum.IsDefined(evento))
        {
            throw new ArgumentOutOfRangeException(nameof(evento), "O evento de pagamento não é válido.");
        }

        if (!_cobrancas.TryGetValue(identificadorExterno, out var registro))
        {
            throw new KeyNotFoundException($"A cobrança '{identificadorExterno}' não foi encontrada.");
        }

        lock (registro)
        {
            ExpirarSeNecessario(registro);

            if (!_eventosProcessados.TryAdd(identificadorEvento, 0))
            {
                return Task.FromResult(new ResultadoWebhookPagamento(
                    registro.Cobranca.Status,
                    EventoDuplicado: true,
                    EventoIgnorado: true));
            }

            if (evento == StatusCobranca.Pendente || registro.Cobranca.Status != StatusCobranca.Pendente)
            {
                return Task.FromResult(new ResultadoWebhookPagamento(
                    registro.Cobranca.Status,
                    EventoDuplicado: false,
                    EventoIgnorado: true));
            }

            registro.Cobranca = registro.Cobranca with { Status = evento };
            return Task.FromResult(new ResultadoWebhookPagamento(
                registro.Cobranca.Status,
                EventoDuplicado: false,
                EventoIgnorado: false));
        }
    }

    private void ExpirarSeNecessario(CobrancaSimulada registro)
    {
        if (registro.Cobranca.Status == StatusCobranca.Pendente &&
            timeProvider.GetUtcNow() >= registro.Cobranca.ExpiraEm)
        {
            registro.Cobranca = registro.Cobranca with { Status = StatusCobranca.Expirada };
        }
    }

    private sealed class CobrancaSimulada(CobrancaPagamento cobranca)
    {
        public CobrancaPagamento Cobranca { get; set; } = cobranca;
    }
}
