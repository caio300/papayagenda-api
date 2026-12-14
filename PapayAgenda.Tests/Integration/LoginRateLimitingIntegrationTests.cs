using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class LoginRateLimitingIntegrationTests
{
    [Fact]
    public async Task LoginPermiteCincoTentativasEBloqueiaASexta()
    {
        using var factory = new CustomWebApplicationFactory(trustForwardedHeaders: true);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await TentarLoginAsync(client, "192.0.2.10");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var bloqueada = await TentarLoginAsync(client, "192.0.2.10");

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        using var body = JsonDocument.Parse(await bloqueada.Content.ReadAsStringAsync());
        Assert.Equal(
            "Muitas tentativas de login. Tente novamente em instantes.",
            body.RootElement.GetProperty("mensagem").GetString());
    }

    [Fact]
    public async Task LoginMantemLimitesSeparadosPorIpEncaminhado()
    {
        using var factory = new CustomWebApplicationFactory(trustForwardedHeaders: true);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var response = await TentarLoginAsync(client, "192.0.2.20");

            if (attempt < 5)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
            else
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
            }
        }

        using var outroIp = await TentarLoginAsync(client, "192.0.2.21");

        Assert.Equal(HttpStatusCode.Unauthorized, outroIp.StatusCode);
    }

    private static async Task<HttpResponseMessage> TentarLoginAsync(HttpClient client, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/login")
        {
            Content = JsonContent.Create(new LoginEstabelecimentoDto
            {
                EmailGestor = "nao-existe@papayagenda.tests",
                Senha = "senha-invalida"
            })
        };
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);

        return await client.SendAsync(request);
    }
}
