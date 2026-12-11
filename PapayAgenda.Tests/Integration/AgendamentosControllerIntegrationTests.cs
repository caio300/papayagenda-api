using System.Net;
using System.Net.Http.Json;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class AgendamentosControllerIntegrationTests
{
    [Fact]
    public async Task PostRetornaCreatedParaHorarioValidoEBadRequestParaConflitoBloqueioOuForaDoHorario()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        await IntegrationTestData.AdicionarHorarioAsync(factory, estabelecimento.Id, DayOfWeek.Monday);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var inicioBase = new DateTime(2026, 1, 5, 9, 0, 0);
        await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            inicioBase.AddHours(1));
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        using var bloqueio = await client.PostAsJsonAsync(
            "/api/BloqueiosAgenda",
            new CriarBloqueioAgendaDto
            {
                EstabelecimentoId = estabelecimento.Id,
                DataHoraInicio = inicioBase.AddHours(3),
                DataHoraFim = inicioBase.AddHours(4)
            });
        Assert.Equal(HttpStatusCode.OK, bloqueio.StatusCode);

        var valido = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, inicioBase, servico.Id));
        var conflito = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, inicioBase.AddHours(1), servico.Id));
        var periodoBloqueado = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, inicioBase.AddHours(3), servico.Id));
        var foraDoHorario = await client.PostAsJsonAsync(
            "/api/Agendamentos",
            NovoAgendamento(estabelecimento.Id, new DateTime(2026, 1, 5, 18, 0, 0), servico.Id));

        Assert.Equal(HttpStatusCode.Created, valido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, conflito.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, periodoBloqueado.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, foraDoHorario.StatusCode);
    }

    [Fact]
    public async Task PostManualRetornaUnauthorizedForbiddenBadRequestOuCreated()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        await IntegrationTestData.AdicionarHorarioAsync(factory, estabelecimento.Id, DayOfWeek.Monday);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var inicio = new DateTime(2026, 1, 5, 9, 0, 0);
        var dto = NovoAgendamentoManual(estabelecimento.Id, inicio, servico.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/Agendamentos/manual", dto)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        dto.EstabelecimentoId = outroEstabelecimento.Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Agendamentos/manual", dto)).StatusCode);

        dto.EstabelecimentoId = estabelecimento.Id;
        dto.ServicoIds.Clear();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Agendamentos/manual", dto)).StatusCode);

        dto.ServicoIds.Add(servico.Id);
        dto.ValorSinal = 50;
        var criado = await client.PostAsJsonAsync("/api/Agendamentos/manual", dto);
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
    }

    [Fact]
    public async Task GetPorEstabelecimentoDiaEIdValidaAutorizacaoEExistencia()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var servicoAlheio = await IntegrationTestData.AdicionarServicoAsync(factory, outroEstabelecimento.Id);
        var inicio = new DateTime(2026, 1, 5, 9, 0, 0);
        var agendamento = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            inicio);
        var alheio = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            outroEstabelecimento.Id,
            servicoAlheio.Id,
            inicio);
        var rotaLista = $"/api/Agendamentos/estabelecimento/{estabelecimento.Id}";
        var rotaDia = $"/api/Agendamentos/estabelecimento/{estabelecimento.Id}/dia?data=2026-01-05";
        var rotaId = $"/api/Agendamentos/{agendamento.Id}";
        var rotaAlheia = $"/api/Agendamentos/estabelecimento/{outroEstabelecimento.Id}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(rotaLista)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(rotaDia)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(rotaId)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rotaLista)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rotaDia)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rotaId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(rotaAlheia)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"/api/Agendamentos/estabelecimento/{outroEstabelecimento.Id}/dia?data=2026-01-05")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/Agendamentos/{alheio.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/Agendamentos/999999")).StatusCode);
    }

    [Fact]
    public async Task GetResumoMensalRetornaOkOuBadRequestParaMesInvalido()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var rotaBase = $"/api/Agendamentos/estabelecimento/{estabelecimento.Id}/resumo-mensal?ano=2026";

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{rotaBase}&mes=1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{rotaBase}&mes=13")).StatusCode);
    }

    [Fact]
    public async Task PatchStatusRetornaUnauthorizedForbiddenNotFoundBadRequestOuOk()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var servicoAlheio = await IntegrationTestData.AdicionarServicoAsync(factory, outroEstabelecimento.Id);
        var pendente = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory, estabelecimento.Id, servico.Id, new DateTime(2026, 1, 5, 9, 0, 0));
        var confirmado = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 5, 10, 0, 0),
            StatusAgendamento.Confirmado);
        var alheio = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory,
            outroEstabelecimento.Id,
            servicoAlheio.Id,
            new DateTime(2026, 1, 5, 9, 0, 0));
        var payload = new AtualizarStatusAgendamentoDto { NovoStatus = StatusAgendamento.Confirmado };

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PatchAsJsonAsync($"/api/Agendamentos/{pendente.Id}/status", payload)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PatchAsJsonAsync($"/api/Agendamentos/{alheio.Id}/status", payload)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PatchAsJsonAsync("/api/Agendamentos/999999/status", payload)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync(
                $"/api/Agendamentos/{confirmado.Id}/status",
                new AtualizarStatusAgendamentoDto { NovoStatus = StatusAgendamento.Pendente })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PatchAsJsonAsync($"/api/Agendamentos/{pendente.Id}/status", payload)).StatusCode);
    }

    [Fact]
    public async Task PatchRemarcarRetornaUnauthorizedForbiddenNotFoundBadRequestOuOk()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        await IntegrationTestData.AdicionarHorarioAsync(factory, estabelecimento.Id, DayOfWeek.Monday);
        var servico = await IntegrationTestData.AdicionarServicoAsync(factory, estabelecimento.Id);
        var servicoAlheio = await IntegrationTestData.AdicionarServicoAsync(factory, outroEstabelecimento.Id);
        var agendamento = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory, estabelecimento.Id, servico.Id, new DateTime(2026, 1, 5, 9, 0, 0));
        var alheio = await IntegrationTestData.AdicionarAgendamentoAsync(
            factory, outroEstabelecimento.Id, servicoAlheio.Id, new DateTime(2026, 1, 5, 9, 0, 0));

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PatchAsJsonAsync(
                $"/api/Agendamentos/{agendamento.Id}/remarcar",
                new RemarcarAgendamentoDto())).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PatchAsJsonAsync(
                $"/api/Agendamentos/{alheio.Id}/remarcar",
                new RemarcarAgendamentoDto())).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PatchAsJsonAsync(
                "/api/Agendamentos/999999/remarcar",
                new RemarcarAgendamentoDto())).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync(
                $"/api/Agendamentos/{agendamento.Id}/remarcar",
                new RemarcarAgendamentoDto { NovaDataHoraInicio = new DateTime(2026, 1, 5, 18, 0, 0) })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PatchAsJsonAsync(
                $"/api/Agendamentos/{agendamento.Id}/remarcar",
                new RemarcarAgendamentoDto { NovaDataHoraInicio = new DateTime(2026, 1, 5, 10, 0, 0) })).StatusCode);
    }

    private static CriarAgendamentoDto NovoAgendamento(int estabelecimentoId, DateTime inicio, int servicoId)
    {
        return new CriarAgendamentoDto
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente de integração",
            ClienteTelefone = "11999999999",
            DataHoraInicio = inicio,
            ServicoIds = new List<int> { servicoId }
        };
    }

    private static CriarAgendamentoManualDto NovoAgendamentoManual(
        int estabelecimentoId,
        DateTime inicio,
        int servicoId)
    {
        return new CriarAgendamentoManualDto
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente manual",
            ClienteTelefone = "11888888888",
            DataHoraInicio = inicio,
            ServicoIds = new List<int> { servicoId },
            StatusInicial = StatusAgendamento.Confirmado
        };
    }
}
