namespace PapayAgenda.Application.Services;

public static class CalculoSinal
{
    public const decimal PercentualPadrao = 50m;

    public static decimal Calcular(decimal valorTotal, decimal? percentual)
    {
        if (valorTotal < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valorTotal), "O valor total não pode ser negativo.");
        }

        var percentualAplicado = percentual ?? PercentualPadrao;
        if (percentualAplicado < 0 || percentualAplicado > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percentual),
                "O percentual do sinal deve estar entre 0 e 100.");
        }

        return decimal.Round(
            valorTotal * percentualAplicado / 100m,
            2,
            MidpointRounding.AwayFromZero);
    }
}
