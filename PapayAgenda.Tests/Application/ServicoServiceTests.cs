using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class ServicoServiceTests
{
    [Fact]
    public async Task CriarAsyncRejeitaEstabelecimentoInexistente()
    {
        using var context = TestDbContextFactory.Create();
        var service = new ServicoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoServico(999)));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(4, 4)]
    public async Task CriarAsyncDefineOrdemValidaEAtivo(
        int ordemInformada,
        int ordemEsperada)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = new Estabelecimento
        {
            Nome = "Estabelecimento",
            Slug = "estabelecimento",
            EmailGestor = "gestor@exemplo.com"
        };
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();
        var service = new ServicoService(context);
        var dto = NovoServico(estabelecimento.Id);
        dto.OrdemExibicao = ordemInformada;

        var resultado = await service.CriarAsync(dto);

        Assert.Equal(ordemEsperada, resultado.OrdemExibicao);
        Assert.True(resultado.Ativo);
        var persistido = await context.Servicos.SingleAsync();
        Assert.Equal(ordemEsperada, persistido.OrdemExibicao);
        Assert.True(persistido.Ativo);
    }

    [Fact]
    public async Task ObterPorEstabelecimentoAsyncFiltraEOrdenaPorOrdemEId()
    {
        using var context = TestDbContextFactory.Create();
        var primeiroEstabelecimento = new Estabelecimento
        {
            Nome = "Primeiro",
            Slug = "primeiro",
            EmailGestor = "primeiro@exemplo.com"
        };
        var segundoEstabelecimento = new Estabelecimento
        {
            Nome = "Segundo",
            Slug = "segundo",
            EmailGestor = "segundo@exemplo.com"
        };
        context.Estabelecimentos.AddRange(primeiroEstabelecimento, segundoEstabelecimento);
        await context.SaveChangesAsync();
        context.Servicos.AddRange(
            CriarServico(30, primeiroEstabelecimento.Id, "Ordem 1 - ID 30", 1),
            CriarServico(10, primeiroEstabelecimento.Id, "Ordem 1 - ID 10", 1),
            CriarServico(5, primeiroEstabelecimento.Id, "Ordem 2", 2),
            CriarServico(1, segundoEstabelecimento.Id, "Outro estabelecimento", 1));
        await context.SaveChangesAsync();
        var service = new ServicoService(context);

        var resultado = (await service.ObterPorEstabelecimentoAsync(primeiroEstabelecimento.Id)).ToList();

        Assert.Equal(new[] { 10, 30, 5 }, resultado.Select(servico => servico.Id));
        Assert.Equal(
            new[] { "Ordem 1 - ID 10", "Ordem 1 - ID 30", "Ordem 2" },
            resultado.Select(servico => servico.Nome));
    }

    [Fact]
    public async Task ObterPorIdAsyncRetornaServicoOuNull()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = new Estabelecimento
        {
            Nome = "Estabelecimento",
            Slug = "estabelecimento",
            EmailGestor = "gestor@exemplo.com"
        };
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();
        var servico = CriarServico(7, estabelecimento.Id, "Corte", 1);
        context.Servicos.Add(servico);
        await context.SaveChangesAsync();
        var service = new ServicoService(context);

        var resultado = await service.ObterPorIdAsync(servico.Id);

        Assert.NotNull(resultado);
        Assert.Equal(servico.Id, resultado.Id);
        Assert.Null(await service.ObterPorIdAsync(999));
    }

    [Fact]
    public async Task RemoverAsyncRetornaFalseQuandoServicoNaoExiste()
    {
        using var context = TestDbContextFactory.Create();
        var service = new ServicoService(context);

        Assert.False(await service.RemoverAsync(999));
    }

    [Fact]
    public async Task RemoverAsyncRejeitaServicoVinculadoAAgendamento()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var servico = await SchedulingTestData.AdicionarServicoAsync(context, estabelecimento.Id);
        await SchedulingTestData.AdicionarAgendamentoAsync(
            context,
            estabelecimento.Id,
            SchedulingTestData.SegundaFeira.AddHours(9),
            PapayAgenda.Domain.Enums.StatusAgendamento.Pendente,
            servico);
        var service = new ServicoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoverAsync(servico.Id));

        Assert.NotNull(await context.Servicos.FindAsync(servico.Id));
    }

    [Fact]
    public async Task RemoverAsyncRemoveServicoSemAgendamentos()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = new Estabelecimento
        {
            Nome = "Estabelecimento",
            Slug = "estabelecimento",
            EmailGestor = "gestor@exemplo.com"
        };
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();
        var servico = CriarServico(0, estabelecimento.Id, "Corte", 1);
        context.Servicos.Add(servico);
        await context.SaveChangesAsync();
        var service = new ServicoService(context);

        Assert.True(await service.RemoverAsync(servico.Id));
        Assert.Null(await context.Servicos.FindAsync(servico.Id));
    }

    private static CriarServicoDto NovoServico(int estabelecimentoId)
    {
        return new CriarServicoDto
        {
            EstabelecimentoId = estabelecimentoId,
            Nome = "Corte",
            Descricao = "Corte de cabelo",
            Preco = 45,
            DuracaoMinutos = 30,
            OrdemExibicao = 1
        };
    }

    private static Servico CriarServico(int id, int estabelecimentoId, string nome, int ordem)
    {
        return new Servico
        {
            Id = id,
            EstabelecimentoId = estabelecimentoId,
            Nome = nome,
            Preco = 45,
            DuracaoMinutos = 30,
            OrdemExibicao = ordem
        };
    }
}
