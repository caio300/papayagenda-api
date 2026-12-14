namespace PapayAgenda.Application.DTOs;

/// <summary>Resumo financeiro do estabelecimento para um intervalo de calendário.</summary>
public sealed record ResumoFinanceiroDto(
    int EstabelecimentoId,
    string Granularidade,
    DateOnly PeriodoInicio,
    DateOnly PeriodoFim,
    decimal ReceitaPeriodo,
    decimal ReceitaPeriodoAnterior,
    decimal VariacaoPercentualPeriodoAnterior,
    decimal CustosOuGastosPeriodo,
    decimal LucroPeriodo,
    decimal MargemPercentual,
    decimal? MetaMensal,
    decimal ValorRestanteMeta,
    decimal PercentualMetaAtingida,
    int DiasAtivos,
    int TotalDiasPeriodo,
    int ClientesAtendidos,
    int ClientesRecorrentes,
    IReadOnlyList<AtividadeFinanceiraDto> AtividadesPeriodo);
