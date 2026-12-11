using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class AgendamentoServiceTests
{
    [Fact]
    public async Task CriarAsyncSomaDuracoesMasIgnoraPrecoDeBrindes()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servicoPago = await SchedulingTestData.AdicionarServicoAsync(
            context, estabelecimento.Id, duracaoMinutos: 60, preco: 100);
        var brinde = await SchedulingTestData.AdicionarServicoAsync(
            context, estabelecimento.Id, duracaoMinutos: 30, preco: 25, eBrindeOuIncluso: true);
        var service = new AgendamentoService(context);

        var resultado = await service.CriarAsync(
            NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), servicoPago.Id, brinde.Id));

        Assert.Equal(SchedulingTestData.SegundaFeira.AddHours(9), resultado.DataHoraInicio);
        Assert.Equal(SchedulingTestData.SegundaFeira.AddHours(10).AddMinutes(30), resultado.DataHoraFim);
        Assert.Equal(100m, resultado.ValorTotal);
        Assert.Equal(new[] { servicoPago.Id, brinde.Id }, resultado.Servicos.Select(s => s.Id).OrderBy(id => id));
    }

    [Fact]
    public async Task CriarAsyncRejeitaEstabelecimentoInexistente()
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(999, SchedulingTestData.SegundaFeira.AddHours(9), 1)));
    }

    [Fact]
    public async Task CriarAsyncRejeitaServicoDeOutroEstabelecimento()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var outroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, outroEstabelecimento.Id);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(
                estabelecimento.Id,
                SchedulingTestData.SegundaFeira.AddHours(9),
                servico.Id)));
    }

    [Fact]
    public async Task CriarAsyncRejeitaServicoInexistente()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), 999)));
    }

    [Fact]
    public async Task CriarAsyncRejeitaAgendamentoQueCruzaParaOutroDia()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var horario = await context.HorariosFuncionamento.SingleAsync();
        horario.HoraInicio = new TimeOnly(20, 0);
        horario.HoraFim = new TimeOnly(23, 59);
        await context.SaveChangesAsync();
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id, duracaoMinutos: 60);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(23).AddMinutes(30), servico.Id)));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task CriarAsyncRejeitaDiaInativoOuSemHorario(
        bool criarHorario,
        bool ativo,
        bool temHoras)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario);
        if (criarHorario)
        {
            var horario = await context.HorariosFuncionamento.SingleAsync();
            horario.Ativo = ativo;
            if (!temHoras)
            {
                horario.HoraInicio = null;
                horario.HoraFim = null;
            }
            await context.SaveChangesAsync();
        }

        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), servico.Id)));
    }

    [Theory]
    [InlineData(7, 45, 30)]
    [InlineData(17, 45, 30)]
    public async Task CriarAsyncRejeitaHorarioForaDoExpediente(int hora, int minuto, int duracao)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(
            context, estabelecimento.Id, duracaoMinutos: duracao);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(
                estabelecimento.Id,
                SchedulingTestData.SegundaFeira.AddHours(hora).AddMinutes(minuto),
                servico.Id)));
    }

    [Fact]
    public async Task CriarAsyncRejeitaConflitoComAgendamentoAtivo()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(
                estabelecimento.Id,
                SchedulingTestData.SegundaFeira.AddHours(9).AddMinutes(15),
                servico.Id)));
    }

    [Fact]
    public async Task CriarAsyncPermiteHorarioDeAgendamentoCancelado()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Cancelado,
            servico);
        var service = new AgendamentoService(context);

        var resultado = await service.CriarAsync(
            NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), servico.Id));

        Assert.NotEqual(0, resultado.Id);
    }

    [Fact]
    public async Task CriarAsyncRejeitaSobreposicaoComBloqueioDeAgenda()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        await SchedulingTestData.AdicionarBloqueioAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9).AddMinutes(15),
            SchedulingTestData.SegundaFeira.AddHours(10));
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoAgendamento(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), servico.Id)));
    }

    [Fact]
    public async Task CriarManualAsyncRejeitaListaDeServicosVazia()
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarManualAsync(NovoAgendamentoManual(1, SchedulingTestData.SegundaFeira, Array.Empty<int>())));
    }

    [Theory]
    [InlineData(StatusAgendamento.Cancelado)]
    [InlineData(StatusAgendamento.Concluido)]
    public async Task CriarManualAsyncRejeitaStatusInicialTerminal(StatusAgendamento status)
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);
        var dto = NovoAgendamentoManual(1, SchedulingTestData.SegundaFeira, new[] { 1 });
        dto.StatusInicial = status;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarManualAsync(dto));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task CriarManualAsyncRejeitaSinalNegativoOuMaiorQueTotal(int valorSinal)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id, preco: 100);
        var service = new AgendamentoService(context);
        var dto = NovoAgendamentoManual(estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), new[] { servico.Id });
        dto.ValorSinal = valorSinal;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarManualAsync(dto));
    }

    [Fact]
    public async Task CriarManualAsyncValidaEstabelecimentoEServicos()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var outroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        var servicoDeOutroEstabelecimento = await SchedulingTestData.AdicionarServicoAsync(context, outroEstabelecimento.Id);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarManualAsync(NovoAgendamentoManual(
                999,
                SchedulingTestData.SegundaFeira.AddHours(9),
                new[] { servicoDeOutroEstabelecimento.Id })));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarManualAsync(NovoAgendamentoManual(
                estabelecimento.Id,
                SchedulingTestData.SegundaFeira.AddHours(9),
                new[] { servicoDeOutroEstabelecimento.Id })));
    }

    [Fact]
    public async Task CriarManualAsyncCalculaFimValorESalvaSinalEStatus()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servicoPago = await SchedulingTestData.AdicionarServicoAsync(
            context, estabelecimento.Id, duracaoMinutos: 45, preco: 80);
        var brinde = await SchedulingTestData.AdicionarServicoAsync(
            context, estabelecimento.Id, duracaoMinutos: 15, preco: 20, eBrindeOuIncluso: true);
        var dto = NovoAgendamentoManual(
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            new[] { servicoPago.Id, brinde.Id });
        dto.ValorSinal = 80;
        dto.StatusInicial = StatusAgendamento.Confirmado;
        var service = new AgendamentoService(context);

        var resultado = await service.CriarManualAsync(dto);

        Assert.Equal(SchedulingTestData.SegundaFeira.AddHours(10), resultado.DataHoraFim);
        Assert.Equal(80m, resultado.ValorTotal);
        Assert.Equal(80m, resultado.ValorSinal);
        Assert.Equal(StatusAgendamento.Confirmado, resultado.Status);
    }

    [Fact]
    public async Task CriarManualAsyncAplicaRegrasDeHorarioConflitoEBloqueio()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var service = new AgendamentoService(context);
        var foraDoHorario = NovoAgendamentoManual(
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(7),
            new[] { servico.Id });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarManualAsync(foraDoHorario));

        await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(10),
            StatusAgendamento.Confirmado,
            servico);
        var conflito = NovoAgendamentoManual(
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(10),
            new[] { servico.Id });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarManualAsync(conflito));

        await SchedulingTestData.AdicionarBloqueioAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(11),
            SchedulingTestData.SegundaFeira.AddHours(12));
        var bloqueado = NovoAgendamentoManual(
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(11),
            new[] { servico.Id });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarManualAsync(bloqueado));
    }

    [Fact]
    public async Task RemarcarAsyncRetornaNullQuandoAgendamentoNaoExiste()
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);

        Assert.Null(await service.RemarcarAsync(999, SchedulingTestData.SegundaFeira.AddHours(9)));
    }

    [Theory]
    [InlineData(StatusAgendamento.Cancelado)]
    [InlineData(StatusAgendamento.Concluido)]
    public async Task RemarcarAsyncRejeitaAgendamentoCanceladoOuConcluido(StatusAgendamento status)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            status,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RemarcarAsync(agendamento.Id, SchedulingTestData.SegundaFeira.AddHours(10)));
    }

    [Fact]
    public async Task RemarcarAsyncAtualizaHorarioIgnorandoOProprioAgendamento()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id, duracaoMinutos: 60);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        var service = new AgendamentoService(context);
        var novoInicio = SchedulingTestData.SegundaFeira.AddHours(9).AddMinutes(30);

        var resultado = await service.RemarcarAsync(agendamento.Id, novoInicio);

        Assert.NotNull(resultado);
        Assert.Equal(novoInicio, resultado.DataHoraInicio);
        Assert.Equal(novoInicio.AddHours(1), resultado.DataHoraFim);
    }

    [Fact]
    public async Task RemarcarAsyncRejeitaNovoHorarioForaDoExpediente()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RemarcarAsync(agendamento.Id, SchedulingTestData.SegundaFeira.AddHours(17).AddMinutes(45)));
    }

    [Fact]
    public async Task RemarcarAsyncRejeitaConflitoComOutroAgendamento()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var primeiro = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(11),
            StatusAgendamento.Confirmado,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RemarcarAsync(primeiro.Id, SchedulingTestData.SegundaFeira.AddHours(11)));
    }

    [Fact]
    public async Task RemarcarAsyncRejeitaHorarioBloqueado()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        await SchedulingTestData.AdicionarBloqueioAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(11),
            SchedulingTestData.SegundaFeira.AddHours(12));
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RemarcarAsync(agendamento.Id, SchedulingTestData.SegundaFeira.AddHours(11)));
    }

    [Fact]
    public async Task AtualizarStatusAsyncRetornaNullQuandoAgendamentoNaoExiste()
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);

        Assert.Null(await service.AtualizarStatusAsync(999, StatusAgendamento.Confirmado));
    }

    [Fact]
    public async Task AtualizarStatusAsyncMantemIdempotenciaQuandoStatusNaoMuda()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Confirmado,
            servico);
        var service = new AgendamentoService(context);

        var resultado = await service.AtualizarStatusAsync(agendamento.Id, StatusAgendamento.Confirmado);

        Assert.NotNull(resultado);
        Assert.Equal(StatusAgendamento.Confirmado, resultado.Status);
    }

    [Theory]
    [InlineData(StatusAgendamento.Cancelado)]
    [InlineData(StatusAgendamento.Concluido)]
    public async Task AtualizarStatusAsyncBloqueiaAlteracaoDeStatusTerminal(StatusAgendamento status)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            status,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarStatusAsync(agendamento.Id, StatusAgendamento.Confirmado));
    }

    [Fact]
    public async Task AtualizarStatusAsyncBloqueiaRetornoDeConfirmadoParaPendente()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Confirmado,
            servico);
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarStatusAsync(agendamento.Id, StatusAgendamento.Pendente));
    }

    [Fact]
    public async Task AtualizarStatusAsyncPermiteTransicaoValida()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var agendamento = await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            StatusAgendamento.Pendente,
            servico);
        var service = new AgendamentoService(context);

        var resultado = await service.AtualizarStatusAsync(agendamento.Id, StatusAgendamento.Confirmado);

        Assert.NotNull(resultado);
        Assert.Equal(StatusAgendamento.Confirmado, resultado.Status);
        Assert.Equal(StatusAgendamento.Confirmado, agendamento.Status);
    }

    [Fact]
    public async Task ConsultasRetornamAgendamentosDoEstabelecimentoEPorId()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var outroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var outroServico = await SchedulingTestData.AdicionarServicoAsync(context, outroEstabelecimento.Id);
        var maisTarde = await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(11), StatusAgendamento.Pendente, servico);
        var maisCedo = await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(9), StatusAgendamento.Confirmado, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, outroEstabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(10), StatusAgendamento.Pendente, outroServico);
        var service = new AgendamentoService(context);

        var resultados = (await service.ObterPorEstabelecimentoAsync(estabelecimento.Id)).ToList();
        var porId = await service.ObterPorIdAsync(maisCedo.Id);

        Assert.Equal(new[] { maisCedo.Id, maisTarde.Id }, resultados.Select(a => a.Id));
        Assert.NotNull(porId);
        Assert.Equal(maisCedo.Id, porId.Id);
        Assert.Null(await service.ObterPorIdAsync(999));
    }

    [Fact]
    public async Task ObterPorDiaAsyncFiltraPorDiaEStatusQuandoInformado()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, SchedulingTestData.SegundaFeira, StatusAgendamento.Pendente, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, SchedulingTestData.SegundaFeira.AddHours(10), StatusAgendamento.Confirmado, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, SchedulingTestData.SegundaFeira.AddDays(1), StatusAgendamento.Pendente, servico);
        var service = new AgendamentoService(context);

        var todosDoDia = (await service.ObterPorDiaAsync(
            estabelecimento.Id,
            DateOnly.FromDateTime(SchedulingTestData.SegundaFeira))).ToList();
        var confirmados = (await service.ObterPorDiaAsync(
            estabelecimento.Id,
            DateOnly.FromDateTime(SchedulingTestData.SegundaFeira),
            StatusAgendamento.Confirmado)).ToList();

        Assert.Equal(2, todosDoDia.Count);
        Assert.Single(confirmados);
        Assert.Equal(StatusAgendamento.Confirmado, confirmados[0].Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task ObterResumoMensalAsyncRejeitaMesForaDoIntervalo(int mes)
    {
        using var context = TestDbContextFactory.Create();
        var service = new AgendamentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ObterResumoMensalAsync(1, 2026, mes));
    }

    [Fact]
    public async Task ObterResumoMensalAsyncAgrupaTotaisEStatusPorDia()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var outroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        var outroServico = await SchedulingTestData.AdicionarServicoAsync(context, outroEstabelecimento.Id);

        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, new DateTime(2026, 2, 1, 9, 0, 0), StatusAgendamento.Pendente, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, new DateTime(2026, 2, 1, 10, 0, 0), StatusAgendamento.Confirmado, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, new DateTime(2026, 2, 2, 9, 0, 0), StatusAgendamento.Concluido, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, new DateTime(2026, 2, 2, 10, 0, 0), StatusAgendamento.Cancelado, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, estabelecimento.Id, new DateTime(2026, 3, 1, 9, 0, 0), StatusAgendamento.Pendente, servico);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context, outroEstabelecimento.Id, new DateTime(2026, 2, 1, 9, 0, 0), StatusAgendamento.Pendente, outroServico);
        var service = new AgendamentoService(context);

        var resumo = (await service.ObterResumoMensalAsync(estabelecimento.Id, 2026, 2)).ToList();

        Assert.Equal(2, resumo.Count);
        Assert.Equal(new DateOnly(2026, 2, 1), resumo[0].Data);
        Assert.Equal(2, resumo[0].QuantidadeTotal);
        Assert.Equal(2, resumo[0].QuantidadeAtivos);
        Assert.Equal(1, resumo[0].Pendentes);
        Assert.Equal(1, resumo[0].Confirmados);
        Assert.Equal(0, resumo[0].Concluidos);
        Assert.Equal(0, resumo[0].Cancelados);

        Assert.Equal(new DateOnly(2026, 2, 2), resumo[1].Data);
        Assert.Equal(2, resumo[1].QuantidadeTotal);
        Assert.Equal(1, resumo[1].QuantidadeAtivos);
        Assert.Equal(0, resumo[1].Pendentes);
        Assert.Equal(0, resumo[1].Confirmados);
        Assert.Equal(1, resumo[1].Concluidos);
        Assert.Equal(1, resumo[1].Cancelados);
    }

    private static CriarAgendamentoDto NovoAgendamento(int estabelecimentoId, DateTime inicio, params int[] servicoIds)
    {
        return new CriarAgendamentoDto
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente",
            ClienteTelefone = "11999999999",
            DataHoraInicio = inicio,
            ServicoIds = servicoIds.ToList()
        };
    }

    private static CriarAgendamentoManualDto NovoAgendamentoManual(
        int estabelecimentoId,
        DateTime inicio,
        int[] servicoIds)
    {
        return new CriarAgendamentoManualDto
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente manual",
            ClienteTelefone = "11999999999",
            DataHoraInicio = inicio,
            ServicoIds = servicoIds.ToList()
        };
    }
}
