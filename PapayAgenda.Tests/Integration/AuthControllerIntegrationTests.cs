using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class AuthControllerIntegrationTests
{
    [Theory]
    [InlineData(null, IntegrationTestData.Password)]
    [InlineData("gestor@papayagenda.tests", null)]
    public async Task LoginRetornaBadRequestQuandoEmailOuSenhaNaoInformados(string? email, string? senha)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var payload = new LoginEstabelecimentoDto
        {
            EmailGestor = email!,
            Senha = senha!
        };

        var response = await client.PostAsJsonAsync("/api/Auth/login", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LoginRetornaUnauthorizedParaEmailInexistenteEstabelecimentoInativoOuSenhaIncorreta()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var inativo = await IntegrationTestData.AdicionarEstabelecimentoAsync(
            factory,
            ativo: false);
        var ativo = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);

        var emailInexistente = await client.PostAsJsonAsync("/api/Auth/login", new LoginEstabelecimentoDto
        {
            EmailGestor = "nao-existe@papayagenda.tests",
            Senha = IntegrationTestData.Password
        });
        var estabelecimentoInativo = await client.PostAsJsonAsync("/api/Auth/login", new LoginEstabelecimentoDto
        {
            EmailGestor = inativo.EmailGestor,
            Senha = IntegrationTestData.Password
        });
        var senhaIncorreta = await client.PostAsJsonAsync("/api/Auth/login", new LoginEstabelecimentoDto
        {
            EmailGestor = ativo.EmailGestor,
            Senha = "senha-errada"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, emailInexistente.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, estabelecimentoInativo.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, senhaIncorreta.StatusCode);
    }

    [Fact]
    public async Task LoginRetornaTokenEInformacoesDoEstabelecimento()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(
            factory,
            fotoPerfilUrl: "/uploads/perfil/loja.jpg");

        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginEstabelecimentoDto
        {
            EmailGestor = estabelecimento.EmailGestor,
            Senha = IntegrationTestData.Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = document.RootElement;
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("token").GetString()));
        Assert.True(body.GetProperty("expiraEm").GetDateTime() > DateTime.UtcNow);
        Assert.Equal(estabelecimento.Id, body.GetProperty("estabelecimentoId").GetInt32());
        Assert.Equal(estabelecimento.Nome, body.GetProperty("nome").GetString());
        Assert.Equal(estabelecimento.Slug, body.GetProperty("slug").GetString());
        Assert.Equal("/uploads/perfil/loja.jpg", body.GetProperty("fotoPerfilUrl").GetString());
    }
}
