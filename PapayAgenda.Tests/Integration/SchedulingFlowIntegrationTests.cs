using System.Net;
using System.Net.Http.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class SchedulingFlowIntegrationTests
{
    [Fact]
    public async Task CadastroLoginAgendaBloqueioAgendamentoRemarcacaoEStatusFuncionamPontaAPonta()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var senha = IntegrationTestData.Password;
        var email = $"fluxo-{Guid.NewGuid():N}@papayagenda.tests";
        var cadastro = await client.PostAsJsonAsync(
            "/api/Estabelecimentos",
            new CriarEstabelecimentoDto
            {
                Nome = "Estabelecimento do fluxo",
                TelefoneWhatsApp = "11999999999",
                EmailGestor = email,
                SenhaHash = senha
            });

        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        var estabelecimento = await cadastro.Content.ReadFromJsonAsync<EstabelecimentoDto>();
        Assert.NotNull(estabelecimento);

        var login = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginEstabelecimentoDto { EmailGestor = email, Senha = senha });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var respostaLogin = await login.Content.ReadFromJsonAsync<RespostaLoginDto>();
        Assert.NotNull(respostaLogin);
        IntegrationTestData.DefinirToken(client, respostaLogin.Token);

        var dataSegunda = ProximaSegundaFeira();
        var atualizarHorario = await client.PutAsJsonAsync(
            $"/api/Estabelecimentos/{estabelecimento.Id}/horarios-funcionamento",
            new[]
            {
                new AtualizarHorarioFuncionamentoDto
                {
                    DiaSemana = DayOfWeek.Monday,
                    Ativo = true,
                    HoraInicio = new TimeOnly(8, 0),
                    HoraFim = new TimeOnly(18, 0)
                }
            });
        Assert.Equal(HttpStatusCode.OK, atualizarHorario.StatusCode);

        var criarServico = await client.PostAsJsonAsync(
            "/api/Servicos",
            new CriarServicoDto
            {
                Nome = "Consulta",
                Descricao = "Consulta de teste",
                Preco = 75,
                DuracaoMinutos = 30
            });
        Assert.Equal(HttpStatusCode.Created, criarServico.StatusCode);
        var servico = await criarServico.Content.ReadFromJsonAsync<ServicoDto>();
        Assert.NotNull(servico);

        var inicioBloqueio = dataSegunda.AddHours(11);
        var criarBloqueio = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            new CriarBloqueioAgendaDto
            {
                EstabelecimentoId = estabelecimento.Id,
                DataHoraInicio = inicioBloqueio,
                DataHoraFim = inicioBloqueio.AddMinutes(30),
                Motivo = "Indisponibilidade de teste"
            });
        Assert.Equal(HttpStatusCode.OK, criarBloqueio.StatusCode);

        var agendamentoBloqueado = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, inicioBloqueio, servico.Id));
        Assert.Equal(HttpStatusCode.BadRequest, agendamentoBloqueado.StatusCode);

        var agendamentoValido = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, dataSegunda.AddHours(9), servico.Id));
        Assert.Equal(HttpStatusCode.Created, agendamentoValido.StatusCode);
        var criado = await agendamentoValido.Content.ReadFromJsonAsync<AgendamentoDto>();
        Assert.NotNull(criado);

        var novaDataHora = dataSegunda.AddHours(10);
        var remarcar = await client.PatchAsJsonAsync(
            $"/api/Agendamentos/{criado.Id}/remarcar",
            new RemarcarAgendamentoDto { NovaDataHoraInicio = novaDataHora });
        Assert.Equal(HttpStatusCode.OK, remarcar.StatusCode);

        var atualizarStatus = await client.PatchAsJsonAsync(
            $"/api/Agendamentos/{criado.Id}/status",
            new AtualizarStatusAgendamentoDto { NovoStatus = StatusAgendamento.Confirmado });
        Assert.Equal(HttpStatusCode.OK, atualizarStatus.StatusCode);
        var atualizado = await atualizarStatus.Content.ReadFromJsonAsync<AgendamentoDto>();
        Assert.NotNull(atualizado);
        Assert.Equal(novaDataHora, atualizado.DataHoraInicio);
        Assert.Equal(StatusAgendamento.Confirmado, atualizado.Status);
    }

    private static CriarAgendamentoDto NovoAgendamento(int estabelecimentoId, DateTime inicio, int servicoId)
    {
        return new CriarAgendamentoDto
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente do fluxo",
            ClienteTelefone = "11888888888",
            DataHoraInicio = inicio,
            ServicoIds = new List<int> { servicoId }
        };
    }

    private static DateTime ProximaSegundaFeira()
    {
        var diasAteSegunda = ((int)DayOfWeek.Monday - (int)DateTime.Today.DayOfWeek + 7) % 7;
        if (diasAteSegunda == 0)
        {
            diasAteSegunda = 7;
        }

        return DateTime.Today.AddDays(diasAteSegunda);
    }
}
