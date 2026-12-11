using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class BloqueioAgendaServiceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CriarAsyncRejeitaFimMenorOuIgualAoInicio(int diferencaMinutos)
    {
        using var context = TestDbContextFactory.Create();
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9);
        var dto = NovoBloqueio(1, inicio, inicio.AddMinutes(diferencaMinutos));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarAsync(dto));
    }

    [Fact]
    public async Task CriarAsyncRejeitaEstabelecimentoInexistente()
    {
        using var context = TestDbContextFactory.Create();
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoBloqueio(999, inicio, inicio.AddHours(1))));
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
            StatusAgendamento.Confirmado,
            servico);
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9).AddMinutes(15);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoBloqueio(estabelecimento.Id, inicio, inicio.AddMinutes(30))));
    }

    [Fact]
    public async Task CriarAsyncPermiteBloqueioSobreAgendamentoCancelado()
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
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9);

        var resultado = await service.CriarAsync(NovoBloqueio(estabelecimento.Id, inicio, inicio.AddHours(1)));

        Assert.NotEqual(0, resultado.Id);
    }

    [Fact]
    public async Task CriarAsyncPersisteBloqueioDiaInteiroEMotivo()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira;
        var fim = inicio.AddDays(1);
        var dto = NovoBloqueio(estabelecimento.Id, inicio, fim);
        dto.DiaInteiro = true;
        dto.Motivo = "  Manutenção  ";

        var resultado = await service.CriarAsync(dto);
        var persistido = await context.BloqueiosAgenda.SingleAsync();

        Assert.Equal(estabelecimento.Id, resultado.EstabelecimentoId);
        Assert.Equal(inicio, resultado.DataHoraInicio);
        Assert.Equal(fim, resultado.DataHoraFim);
        Assert.True(resultado.DiaInteiro);
        Assert.Equal("Manutenção", resultado.Motivo);
        Assert.True(persistido.DiaInteiro);
        Assert.Equal("Manutenção", persistido.Motivo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ObterPorPeriodoAsyncRejeitaFimMenorOuIgualAoInicio(int diferencaMinutos)
    {
        using var context = TestDbContextFactory.Create();
        var service = new BloqueioAgendaService(context);
        var inicio = SchedulingTestData.SegundaFeira.AddHours(9);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ObterPorPeriodoAsync(1, inicio, inicio.AddMinutes(diferencaMinutos)));
    }

    [Fact]
    public async Task ObterPorPeriodoAsyncRetornaBloqueiosQueInterceptamIntervaloEmOrdem()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var outroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        var inicioPeriodo = SchedulingTestData.SegundaFeira.AddHours(10);
        var fimPeriodo = inicioPeriodo.AddHours(1);

        var tocaInicio = await SchedulingTestData.AdicionarBloqueioAsync(
            context, estabelecimento.Id, inicioPeriodo.AddHours(-1), inicioPeriodo);
        var sobrepoeInicio = await SchedulingTestData.AdicionarBloqueioAsync(
            context, estabelecimento.Id, inicioPeriodo.AddMinutes(-30), inicioPeriodo.AddMinutes(30));
        var contemPeriodo = await SchedulingTestData.AdicionarBloqueioAsync(
            context, estabelecimento.Id, inicioPeriodo.AddHours(-1), fimPeriodo.AddHours(1));
        var interno = await SchedulingTestData.AdicionarBloqueioAsync(
            context, estabelecimento.Id, inicioPeriodo.AddMinutes(30), fimPeriodo.AddMinutes(30));
        await SchedulingTestData.AdicionarBloqueioAsync(
            context, estabelecimento.Id, fimPeriodo, fimPeriodo.AddHours(1));
        await SchedulingTestData.AdicionarBloqueioAsync(
            context, outroEstabelecimento.Id, inicioPeriodo, fimPeriodo);
        var service = new BloqueioAgendaService(context);

        var resultado = (await service.ObterPorPeriodoAsync(
            estabelecimento.Id,
            inicioPeriodo,
            fimPeriodo)).ToList();

        Assert.Equal(
            new[] { contemPeriodo.Id, sobrepoeInicio.Id, interno.Id },
            resultado.Select(b => b.Id));
        Assert.DoesNotContain(resultado, bloqueio => bloqueio.Id == tocaInicio.Id);
    }

    [Fact]
    public async Task RemoverAsyncRetornaFalseSeNaoExistirETrueAoRemover()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var bloqueio = await SchedulingTestData.AdicionarBloqueioAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            SchedulingTestData.SegundaFeira.AddHours(10));
        var service = new BloqueioAgendaService(context);

        Assert.False(await service.RemoverAsync(999));
        Assert.True(await service.RemoverAsync(bloqueio.Id));
        Assert.Empty(await context.BloqueiosAgenda.ToListAsync());
    }

    private static CriarBloqueioAgendaDto NovoBloqueio(int estabelecimentoId, DateTime inicio, DateTime fim)
    {
        return new CriarBloqueioAgendaDto
        {
            EstabelecimentoId = estabelecimentoId,
            DataHoraInicio = inicio,
            DataHoraFim = fim
        };
    }
}
