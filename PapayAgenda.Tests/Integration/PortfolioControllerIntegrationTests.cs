using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class PortfolioControllerIntegrationTests
{
    [Fact]
    public async Task GetPorEstabelecimentoRetornaPortfolio()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        await IntegrationTestData.AdicionarFotoAsync(factory, estabelecimento.Id);

        var response = await client.GetAsync($"/api/Portfolio/estabelecimento/{estabelecimento.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fotos = await response.Content.ReadFromJsonAsync<List<FotoPortfolioDto>>();
        Assert.NotNull(fotos);
        Assert.Single(fotos);
        Assert.Equal(estabelecimento.Id, fotos[0].EstabelecimentoId);
    }

    [Fact]
    public async Task PostMultipartRetornaUnauthorizedForbiddenBadRequestOuCreated()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var rota = "/api/Portfolio";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(rota, CriarArquivo(estabelecimento.Id))).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(rota, CriarArquivo(estabelecimento.Id))).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        using (var semArquivo = new MultipartFormDataContent())
        {
            semArquivo.Add(new StringContent(estabelecimento.Id.ToString()), "estabelecimentoId");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(rota, semArquivo)).StatusCode);
        }

        var respostaCriacao = await client.PostAsync(rota, CriarArquivo(estabelecimento.Id, ordem: 4));
        Assert.Equal(HttpStatusCode.Created, respostaCriacao.StatusCode);
        var foto = await respostaCriacao.Content.ReadFromJsonAsync<FotoPortfolioDto>();
        Assert.NotNull(foto);
        Assert.Equal(estabelecimento.Id, foto.EstabelecimentoId);
        Assert.Equal(4, foto.OrdemExibicao);
        Assert.StartsWith("/uploads/portfolio/estabelecimento-", foto.UrlImagem);
    }

    [Fact]
    public async Task PatchOrdemRetornaUnauthorizedForbiddenNotFoundOuNoContent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var foto = await IntegrationTestData.AdicionarFotoAsync(factory, estabelecimento.Id);
        var payload = new AtualizarOrdemPortfolioDto { OrdemExibicao = 3 };

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PatchAsJsonAsync($"/api/Portfolio/{foto.Id}/ordem", payload)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PatchAsJsonAsync($"/api/Portfolio/{foto.Id}/ordem", payload)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PatchAsJsonAsync("/api/Portfolio/999999/ordem", payload)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/Portfolio/{foto.Id}/ordem", payload)).StatusCode);
    }

    [Fact]
    public async Task DeleteRetornaUnauthorizedForbiddenNotFoundOuNoContent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var foto = await IntegrationTestData.AdicionarFotoAsync(factory, estabelecimento.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/api/Portfolio/{foto.Id}")).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/Portfolio/{foto.Id}")).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/Portfolio/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/Portfolio/{foto.Id}")).StatusCode);
    }

    private static MultipartFormDataContent CriarArquivo(int estabelecimentoId, int? ordem = null)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(estabelecimentoId.ToString()), "estabelecimentoId");
        if (ordem.HasValue)
        {
            form.Add(new StringContent(ordem.Value.ToString()), "ordemExibicao");
        }

        var arquivo = new ByteArrayContent(new byte[] { 1, 2, 3 });
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(arquivo, "arquivo", "portfolio.jpg");
        return form;
    }
}
