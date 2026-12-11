using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class EstabelecimentosControllerIntegrationTests
{
    [Fact]
    public async Task PostCriaEstabelecimentoComSeteDiasDeFuncionamento()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var dto = NovoEstabelecimento("Loja nova");

        var response = await client.PostAsJsonAsync("/api/Estabelecimentos", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criado = await response.Content.ReadFromJsonAsync<EstabelecimentoDto>();
        Assert.NotNull(criado);
        var horariosResponse = await client.GetAsync(
            $"/api/Estabelecimentos/{criado.Id}/horarios-funcionamento");
        Assert.Equal(HttpStatusCode.OK, horariosResponse.StatusCode);
        var horarios = await horariosResponse.Content.ReadFromJsonAsync<List<HorarioFuncionamentoDto>>();
        Assert.NotNull(horarios);
        Assert.Equal(7, horarios.Count);
        Assert.Contains(horarios, horario =>
            horario.DiaSemana == DayOfWeek.Sunday &&
            !horario.Ativo &&
            horario.HoraInicio == null &&
            horario.HoraFim == null);
        Assert.Contains(horarios, horario =>
            horario.DiaSemana == DayOfWeek.Saturday &&
            horario.Ativo &&
            horario.HoraInicio == new TimeOnly(8, 0) &&
            horario.HoraFim == new TimeOnly(12, 0));
        Assert.All(
            horarios.Where(horario => horario.DiaSemana >= DayOfWeek.Monday && horario.DiaSemana <= DayOfWeek.Friday),
            horario =>
            {
                Assert.True(horario.Ativo);
                Assert.Equal(new TimeOnly(8, 0), horario.HoraInicio);
                Assert.Equal(new TimeOnly(18, 0), horario.HoraFim);
            });
    }

    [Fact]
    public async Task PostRetornaBadRequestParaDuplicidadeOuSenhaCurta()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var dto = NovoEstabelecimento("Loja duplicada");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/Estabelecimentos", dto)).StatusCode);

        var duplicado = await client.PostAsJsonAsync("/api/Estabelecimentos", dto);
        var senhaCurta = NovoEstabelecimento("Outra loja");
        senhaCurta.SenhaHash = "12345";
        var respostaSenhaCurta = await client.PostAsJsonAsync("/api/Estabelecimentos", senhaCurta);

        Assert.Equal(HttpStatusCode.BadRequest, duplicado.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, respostaSenhaCurta.StatusCode);
    }

    [Fact]
    public async Task GetTodosExigeRoleAdmin()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var gestor = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var admin = await IntegrationTestData.AdicionarEstabelecimentoAsync(
            factory,
            email: IntegrationTestData.AdminEmail);

        var semToken = await client.GetAsync("/api/Estabelecimentos");
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, gestor));
        var comRoleGestor = await client.GetAsync("/api/Estabelecimentos");
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, admin));
        var comRoleAdmin = await client.GetAsync("/api/Estabelecimentos");

        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, comRoleGestor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, comRoleAdmin.StatusCode);
    }

    [Fact]
    public async Task GetPorSlugRetornaOkOuNotFound()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/Estabelecimentos/{estabelecimento.Slug}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync("/api/Estabelecimentos/slug-inexistente")).StatusCode);
    }

    [Fact]
    public async Task GetEPutHorariosRetornamCodigosEsperados()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var rota = $"/api/Estabelecimentos/{estabelecimento.Id}/horarios-funcionamento";
        var atualizacoes = new[]
        {
            new AtualizarHorarioFuncionamentoDto
            {
                DiaSemana = DayOfWeek.Monday,
                Ativo = true,
                HoraInicio = new TimeOnly(9, 0),
                HoraFim = new TimeOnly(17, 0)
            }
        };

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rota)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync("/api/Estabelecimentos/999999/horarios-funcionamento")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync(rota, atualizacoes)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(rota, atualizacoes)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync(rota, Array.Empty<AtualizarHorarioFuncionamentoDto>())).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PutAsJsonAsync(rota, atualizacoes)).StatusCode);
    }

    [Fact]
    public async Task PostFotoPerfilRetornaCodigosEsperadosEProcessaMultipart()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var rota = $"/api/Estabelecimentos/{estabelecimento.Id}/foto-perfil";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(rota, CriarArquivo())).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(rota, CriarArquivo())).StatusCode);

        var tokenEstabelecimentoInexistente = IntegrationTestData.GerarToken(factory, new Estabelecimento
        {
            Id = 999999,
            Slug = "inexistente",
            EmailGestor = "inexistente@papayagenda.tests"
        });
        IntegrationTestData.DefinirToken(client, tokenEstabelecimentoInexistente);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/Estabelecimentos/999999/foto-perfil", CriarArquivo())).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        using (var semArquivo = new MultipartFormDataContent())
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(rota, semArquivo)).StatusCode);
        }

        using var comArquivo = CriarArquivo();
        var respostaUpload = await client.PostAsync(rota, comArquivo);
        Assert.Equal(HttpStatusCode.OK, respostaUpload.StatusCode);
        using var json = JsonDocument.Parse(await respostaUpload.Content.ReadAsStringAsync());
        Assert.Equal(estabelecimento.Id, json.RootElement.GetProperty("id").GetInt32());
        Assert.StartsWith(
            $"/uploads/perfil/estabelecimento-{estabelecimento.Id}/",
            json.RootElement.GetProperty("fotoPerfilUrl").GetString());
    }

    private static CriarEstabelecimentoDto NovoEstabelecimento(string nome)
    {
        return new CriarEstabelecimentoDto
        {
            Nome = nome,
            TelefoneWhatsApp = "11999999999",
            EmailGestor = $"{Guid.NewGuid():N}@papayagenda.tests",
            SenhaHash = IntegrationTestData.Password
        };
    }

    private static MultipartFormDataContent CriarArquivo()
    {
        var form = new MultipartFormDataContent();
        var arquivo = new ByteArrayContent(new byte[] { 1, 2, 3 });
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(arquivo, "arquivo", "foto.jpg");
        return form;
    }
}
