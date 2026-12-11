using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class BloqueiosAgendaControllerIntegrationTests
{
    [Fact]
    public async Task PostRetornaUnauthorizedForbiddenBadRequestOuOk()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var inicioConflito = new DateTime(2026, 1, 5, 9, 0, 0);
        await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            inicioConflito);

        var semToken = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimento.Id, inicioConflito.AddHours(2), inicioConflito.AddHours(3)));
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        var outroEstabelecimentoResponse = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(outroEstabelecimento.Id, inicioConflito.AddHours(2), inicioConflito.AddHours(3)));
        var intervaloInvalido = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimento.Id, inicioConflito, inicioConflito));
        var conflito = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimento.Id, inicioConflito.AddMinutes(15), inicioConflito.AddMinutes(45)));
        var valido = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimento.Id, inicioConflito.AddHours(2), inicioConflito.AddHours(3)));

        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outroEstabelecimentoResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, intervaloInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, conflito.StatusCode);
        Assert.Equal(HttpStatusCode.OK, valido.StatusCode);
        var bloqueio = await valido.Content.ReadFromJsonAsync<BloqueioAgendaDto>();
        Assert.NotNull(bloqueio);
        Assert.Equal(estabelecimento.Id, bloqueio.EstabelecimentoId);
    }

    [Fact]
    public async Task GetPorEstabelecimentoRetornaOkOuBadRequestParaPeriodo()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var inicio = new DateTime(2026, 1, 5, 9, 0, 0);
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        var criarBloqueio = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimento.Id, inicio, inicio.AddHours(1)));
        Assert.Equal(HttpStatusCode.OK, criarBloqueio.StatusCode);
        var queryValida = CriarQuery(inicio.AddMinutes(-30), inicio.AddHours(2));
        var queryInvalida = CriarQuery(inicio.AddHours(1), inicio);

        var valido = await client.GetAsync(
            $"/api/BloqueiosAgenda/estabelecimento/{estabelecimento.Id}?{queryValida}");
        var invalido = await client.GetAsync(
            $"/api/BloqueiosAgenda/estabelecimento/{estabelecimento.Id}?{queryInvalida}");

        Assert.Equal(HttpStatusCode.OK, valido.StatusCode);
        var bloqueios = await valido.Content.ReadFromJsonAsync<List<BloqueioAgendaDto>>();
        Assert.NotNull(bloqueios);
        Assert.Single(bloqueios);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
    }

    [Fact]
    public async Task DeleteRetornaUnauthorizedForbiddenNotFoundOuNoContent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var inicio = new DateTime(2026, 1, 5, 9, 0, 0);
        var bloqueioProprio = await CriarBloqueioAsync(factory, estabelecimento.Id, inicio);
        var bloqueioAlheio = await CriarBloqueioAsync(factory, outroEstabelecimento.Id, inicio);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.DeleteAsync($"/api/BloqueiosAgenda/{bloqueioProprio.Id}")).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.DeleteAsync($"/api/BloqueiosAgenda/{bloqueioAlheio.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.DeleteAsync("/api/BloqueiosAgenda/999999")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/BloqueiosAgenda/{bloqueioProprio.Id}")).StatusCode);
    }

    private static CriarBloqueioAgendaDto NovoBloqueio(int estabelecimentoId, DateTime inicio, DateTime fim)
    {
        return new CriarBloqueioAgendaDto
        {
            EstabelecimentoId = estabelecimentoId,
            DataHoraInicio = inicio,
            DataHoraFim = fim,
            DiaInteiro = false,
            Motivo = "Teste de integração"
        };
    }

    private static async Task<BloqueioAgendaDto> CriarBloqueioAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        DateTime inicio)
    {
        using var client = factory.CreateClient();
        IntegrationTestData.DefinirToken(
            client,
            IntegrationTestData.GerarToken(
                factory,
                new Estabelecimento
                {
                    Id = estabelecimentoId,
                    Slug = "loja-de-teste",
                    EmailGestor = "gestor@papayagenda.tests"
                }));
        using var response = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            NovoBloqueio(estabelecimentoId, inicio, inicio.AddHours(1)));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BloqueioAgendaDto>())!;
    }

    private static string CriarQuery(DateTime inicio, DateTime fim)
    {
        var inicioTexto = Uri.EscapeDataString(inicio.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
        var fimTexto = Uri.EscapeDataString(fim.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
        return $"inicio={inicioTexto}&fim={fimTexto}";
    }
}
