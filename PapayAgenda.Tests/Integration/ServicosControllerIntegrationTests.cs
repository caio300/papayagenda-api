using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class ServicosControllerIntegrationTests
{
    [Fact]
    public async Task PostRetornaUnauthorizedForbiddenBadRequestOuCreated()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var dto = NovoServico();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/Servicos", dto)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        dto.EstabelecimentoId = outroEstabelecimento.Id;
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("/api/Servicos", dto)).StatusCode);

        using var jsonInvalido = new StringContent("{", Encoding.UTF8, "application/json");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/Servicos", jsonInvalido)).StatusCode);

        dto.EstabelecimentoId = estabelecimento.Id;
        var criada = await client.PostAsJsonAsync("/api/Servicos", dto);
        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);
    }

    [Fact]
    public async Task GetPorEstabelecimentoEPorIdRetornamOkOuNotFound()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var primeiro = await IntegrationTestData.AdicionarServicoAsync(
            factory, estabelecimento.Id, nome: "Primeiro");
        await IntegrationTestData.AdicionarServicoAsync(factory, outroEstabelecimento.Id, nome: "Outro");

        var lista = await client.GetAsync($"/api/Servicos/estabelecimento/{estabelecimento.Id}");
        var porId = await client.GetAsync($"/api/Servicos/{primeiro.Id}");
        var inexistente = await client.GetAsync("/api/Servicos/999999");

        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal(HttpStatusCode.OK, porId.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        var servicos = await lista.Content.ReadFromJsonAsync<List<ServicoDto>>();
        Assert.NotNull(servicos);
        Assert.Single(servicos);
        Assert.Equal(estabelecimento.Id, servicos[0].EstabelecimentoId);
    }

    [Fact]
    public async Task DeleteRetornaUnauthorizedForbiddenNotFoundBadRequestOuNoContent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var vinculado = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var livre = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        await IntegrationTestData.AdicionarAgendamentoAsync(factory, estabelecimento.Id, vinculado.Id);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.DeleteAsync($"/api/Servicos/{livre.Id}")).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.DeleteAsync($"/api/Servicos/{livre.Id}")).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/Servicos/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"/api/Servicos/{vinculado.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/Servicos/{livre.Id}")).StatusCode);
    }

    [Fact]
    public async Task PostImagemRetornaUnauthorizedForbiddenNotFoundBadRequestOuOk()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var rota = $"/api/Servicos/{servico.Id}/imagem";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(rota, CriarArquivo())).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(rota, CriarArquivo())).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/Servicos/999999/imagem", CriarArquivo())).StatusCode);
        using (var semArquivo = new MultipartFormDataContent())
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(rota, semArquivo)).StatusCode);
        }

        var respostaUpload = await client.PostAsync(rota, CriarArquivo());
        Assert.Equal(HttpStatusCode.OK, respostaUpload.StatusCode);
    }

    private static CriarServicoDto NovoServico()
    {
        return new CriarServicoDto
        {
            Nome = "Corte",
            Descricao = "Corte de cabelo",
            Preco = 45,
            DuracaoMinutos = 30
        };
    }

    private static MultipartFormDataContent CriarArquivo()
    {
        var form = new MultipartFormDataContent();
        var arquivo = new ByteArrayContent(new byte[] { 1, 2, 3 });
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(arquivo, "arquivo", "servico.jpg");
        return form;
    }
}
