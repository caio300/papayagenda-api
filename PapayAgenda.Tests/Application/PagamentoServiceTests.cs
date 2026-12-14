using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class PagamentoServiceTests
{
    [Fact]
    public void CalculoSinalAplicaPercentuaisConfiguradosEPadrao()
    {
        Assert.Equal(60m, CalculoSinal.Calcular(120m, 50m));
        Assert.Equal(108m, CalculoSinal.Calcular(180m, 60m));
        Assert.Equal(60m, CalculoSinal.Calcular(120m, null));
    }

    [Fact]
    public async Task CriarCobrancaSinalDefineValorEExpiracaoDeCincoMinutos()
    {
        using var context = TestDbContextFactory.Create();
        var agora = DateTimeOffset.UtcNow;
        var timeProvider = new RelogioFalso(agora);
        var agendamento = await PrepararAgendamentoAsync(context, percentual: 60, valorTotal: 120);
        var gateway = new MockPagamentoGateway(timeProvider);
        var service = new PagamentoService(context, gateway, timeProvider);

        var cobranca = await service.CriarCobrancaSinalAsync(agendamento.Id);

        Assert.Equal(72m, cobranca.Valor);
        Assert.Equal(StatusCobranca.Pendente, cobranca.Status);
        Assert.Equal(TimeSpan.FromMinutes(5), cobranca.ExpiraEm - cobranca.CriadaEm);
        Assert.Equal(cobranca.IdentificadorExterno, agendamento.CobrancaExternaId);
        Assert.Equal(cobranca.ExpiraEm.UtcDateTime, agendamento.PagamentoExpiraEmUtc);
        Assert.False(string.IsNullOrWhiteSpace(cobranca.LinkPagamento));
        Assert.False(string.IsNullOrWhiteSpace(cobranca.CodigoPagamento));
    }

    [Fact]
    public async Task WebhookAprovadoDentroDoPrazoConfirmaAgendamento()
    {
        using var context = TestDbContextFactory.Create();
        var timeProvider = new RelogioFalso(DateTimeOffset.UtcNow);
        var agendamento = await PrepararAgendamentoAsync(context);
        var service = new PagamentoService(
            context,
            new MockPagamentoGateway(timeProvider),
            timeProvider);
        var cobranca = await service.CriarCobrancaSinalAsync(agendamento.Id);

        var resultado = await service.ProcessarWebhookAsync(
            cobranca.IdentificadorExterno,
            StatusCobranca.Aprovada,
            "evento-aprovado-1");

        Assert.False(resultado.EventoIgnorado);
        Assert.Equal(StatusAgendamento.Confirmado, agendamento.Status);
        Assert.Equal(StatusCobranca.Aprovada, agendamento.StatusCobrancaPagamento);
    }

    [Fact]
    public async Task CobrancaExpiradaCancelaAgendamentoELiberaHorarioEIgnoraWebhookTardio()
    {
        using var context = TestDbContextFactory.Create();
        var timeProvider = new RelogioFalso(DateTimeOffset.UtcNow);
        var agendamento = await PrepararAgendamentoAsync(context);
        var service = new PagamentoService(
            context,
            new MockPagamentoGateway(timeProvider),
            timeProvider);
        var cobranca = await service.CriarCobrancaSinalAsync(agendamento.Id);
        timeProvider.Avancar(TimeSpan.FromMinutes(5));

        var respostaTardia = await service.ProcessarWebhookAsync(
            cobranca.IdentificadorExterno,
            StatusCobranca.Aprovada,
            "evento-tardio-1");

        Assert.True(respostaTardia.EventoIgnorado);
        Assert.Equal(StatusCobranca.Expirada, respostaTardia.StatusAtual);
        Assert.Equal(StatusAgendamento.Cancelado, agendamento.Status);
        Assert.Equal(StatusCobranca.Expirada, agendamento.StatusCobrancaPagamento);

        var servico = await context.Servicos.SingleAsync(s =>
            s.EstabelecimentoId == agendamento.EstabelecimentoId);
        var novoAgendamento = await new AgendamentoService(context).CriarAsync(new CriarAgendamentoDto
        {
            ClienteNome = "Cliente seguinte",
            ClienteTelefone = "11999999998",
            DataHoraInicio = SchedulingTestData.SegundaFeira.AddHours(9),
            EstabelecimentoId = agendamento.EstabelecimentoId,
            ServicoIds = new List<int> { servico.Id }
        });

        Assert.NotEqual(agendamento.Id, novoAgendamento.Id);
    }

    [Fact]
    public async Task WebhookDuplicadoNaoReaplicaTransicaoDePagamento()
    {
        using var context = TestDbContextFactory.Create();
        var timeProvider = new RelogioFalso(DateTimeOffset.UtcNow);
        var agendamento = await PrepararAgendamentoAsync(context);
        var service = new PagamentoService(
            context,
            new MockPagamentoGateway(timeProvider),
            timeProvider);
        var cobranca = await service.CriarCobrancaSinalAsync(agendamento.Id);

        await service.ProcessarWebhookAsync(
            cobranca.IdentificadorExterno,
            StatusCobranca.Aprovada,
            "evento-unico-1");
        var duplicado = await service.ProcessarWebhookAsync(
            cobranca.IdentificadorExterno,
            StatusCobranca.Recusada,
            "evento-unico-1");

        Assert.True(duplicado.EventoDuplicado);
        Assert.Equal(StatusCobranca.Aprovada, duplicado.StatusAtual);
        Assert.Equal(StatusAgendamento.Confirmado, agendamento.Status);
    }

    [Fact]
    public async Task CriarNovoAgendamentoCancelaCobrancaExpiradaELiberaHorario()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9);
        var expirado = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            inicio,
            StatusAgendamento.Pendente,
            servico);
        expirado.PagamentoExpiraEmUtc = DateTime.UtcNow.AddSeconds(-1);
        expirado.StatusCobrancaPagamento = StatusCobranca.Pendente;
        await context.SaveChangesAsync();

        var service = new AgendamentoService(context);
        var novo = await service.CriarAsync(new CriarAgendamentoDto
        {
            ClienteNome = "Novo cliente",
            ClienteTelefone = "11999999999",
            DataHoraInicio = inicio,
            EstabelecimentoId = estabelecimento.Id,
            ServicoIds = new List<int> { servico.Id }
        });

        Assert.Equal(StatusAgendamento.Cancelado, expirado.Status);
        Assert.Equal(StatusCobranca.Expirada, expirado.StatusCobrancaPagamento);
        Assert.NotEqual(expirado.Id, novo.Id);
    }

    private static async Task<Agendamento> PrepararAgendamentoAsync(
        AppDbContext context,
        decimal percentual = 50,
        decimal valorTotal = 120)
    {
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        estabelecimento.PercentualSinal = percentual;
        var servico = await SchedulingTestData.AdicionarServicoAsync(
            context,
            estabelecimento.Id,
            preco: valorTotal);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        agendamento.ValorTotal = valorTotal;
        await context.SaveChangesAsync();
        return agendamento;
    }

    private sealed class RelogioFalso(DateTimeOffset agora) : TimeProvider
    {
        private DateTimeOffset _agora = agora;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan duracao) => _agora = _agora.Add(duracao);
    }
}
