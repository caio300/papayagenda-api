using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class EstabelecimentoServiceTests
{
    [Theory]
    [InlineData("", "Meu Estabelecimento", "meu-estabelecimento")]
    [InlineData(" Minha Loja! 2026 ", "Nome ignorado", "minha-loja-2026")]
    public async Task CriarAsyncGeraSlugValido(string slug, string nome, string slugEsperado)
    {
        using var context = TestDbContextFactory.Create();
        var service = new EstabelecimentoService(context);

        var resultado = await service.CriarAsync(NovoEstabelecimento(nome, slug));

        Assert.Equal(slugEsperado, resultado.Slug);
    }

    [Fact]
    public async Task CriarAsyncRejeitaSlugDuplicado()
    {
        using var context = TestDbContextFactory.Create();
        context.Estabelecimentos.Add(new Estabelecimento
        {
            Nome = "Existente",
            Slug = "minha-loja",
            EmailGestor = "outro@exemplo.com"
        });
        await context.SaveChangesAsync();
        var service = new EstabelecimentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoEstabelecimento(slug: "minha-loja")));
    }

    [Fact]
    public async Task CriarAsyncRejeitaEmailDuplicadoSemDiferenciarMaiusculas()
    {
        using var context = TestDbContextFactory.Create();
        context.Estabelecimentos.Add(new Estabelecimento
        {
            Nome = "Existente",
            Slug = "existente",
            EmailGestor = "GESTOR@EXEMPLO.COM"
        });
        await context.SaveChangesAsync();
        var service = new EstabelecimentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CriarAsync(NovoEstabelecimento(email: "gestor@exemplo.com")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("12345")]
    public async Task CriarAsyncRejeitaSenhaVaziaOuMenorQueSeisCaracteres(string senha)
    {
        using var context = TestDbContextFactory.Create();
        var service = new EstabelecimentoService(context);
        var dto = NovoEstabelecimento();
        dto.SenhaHash = senha;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarAsync(dto));

        Assert.Empty(await context.Estabelecimentos.ToListAsync());
    }

    [Fact]
    public async Task CriarAsyncGeraHashDeSenhaEHorariosPadraoParaOsSeteDias()
    {
        using var context = TestDbContextFactory.Create();
        var service = new EstabelecimentoService(context);
        var dto = NovoEstabelecimento();

        var resultado = await service.CriarAsync(dto);
        var estabelecimento = await context.Estabelecimentos
            .Include(e => e.HorariosFuncionamento)
            .SingleAsync(e => e.Id == resultado.Id);

        Assert.NotEqual(dto.SenhaHash, estabelecimento.SenhaHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<Estabelecimento>()
                .VerifyHashedPassword(estabelecimento, estabelecimento.SenhaHash, dto.SenhaHash));

        var horarios = estabelecimento.HorariosFuncionamento.ToDictionary(h => h.DiaSemana);
        Assert.Equal(7, horarios.Count);
        Assert.False(horarios[DayOfWeek.Sunday].Ativo);
        Assert.Null(horarios[DayOfWeek.Sunday].HoraInicio);
        Assert.Null(horarios[DayOfWeek.Sunday].HoraFim);

        AssertHorario(horarios[DayOfWeek.Saturday], new TimeOnly(8, 0), new TimeOnly(12, 0));
        foreach (var dia in new[]
                 {
                     DayOfWeek.Monday,
                     DayOfWeek.Tuesday,
                     DayOfWeek.Wednesday,
                     DayOfWeek.Thursday,
                     DayOfWeek.Friday
                 })
        {
            AssertHorario(horarios[dia], new TimeOnly(8, 0), new TimeOnly(18, 0));
        }
    }

    [Fact]
    public async Task CriarAsyncPermiteConfigurarPercentualSinal()
    {
        using var context = TestDbContextFactory.Create();
        var dto = NovoEstabelecimento();
        dto.PercentualSinal = 60m;
        dto.MetaMensal = 1200m;

        var resultado = await new EstabelecimentoService(context).CriarAsync(dto);

        Assert.Equal(60m, resultado.PercentualSinal);
        Assert.Equal(1200m, resultado.MetaMensal);
        var estabelecimento = await context.Estabelecimentos.SingleAsync();
        Assert.Equal(60m, estabelecimento.PercentualSinal);
        Assert.Equal(1200m, estabelecimento.MetaMensal);
    }

    [Fact]
    public async Task ObterPorSlugAsyncEObterTodosAsyncRetornamEstabelecimentosCadastrados()
    {
        using var context = TestDbContextFactory.Create();
        var primeiro = new Estabelecimento
        {
            Nome = "Primeiro",
            Slug = "primeiro",
            EmailGestor = "primeiro@exemplo.com"
        };
        var segundo = new Estabelecimento
        {
            Nome = "Segundo",
            Slug = "segundo",
            EmailGestor = "segundo@exemplo.com"
        };
        context.Estabelecimentos.AddRange(primeiro, segundo);
        await context.SaveChangesAsync();
        var service = new EstabelecimentoService(context);

        var encontrado = await service.ObterPorSlugAsync("segundo");
        var todos = (await service.ObterTodosAsync()).ToList();

        Assert.NotNull(encontrado);
        Assert.Equal(segundo.Id, encontrado.Id);
        Assert.Contains(todos, estabelecimento => estabelecimento.Slug == "primeiro");
        Assert.Contains(todos, estabelecimento => estabelecimento.Slug == "segundo");
        Assert.Null(await service.ObterPorSlugAsync("inexistente"));
    }

    [Fact]
    public async Task ObterHorariosEAtualizarHorariosRejeitamEstabelecimentoInexistente()
    {
        using var context = TestDbContextFactory.Create();
        var service = new EstabelecimentoService(context);
        var atualizacao = new[]
        {
            new AtualizarHorarioFuncionamentoDto
            {
                DiaSemana = DayOfWeek.Monday,
                Ativo = true,
                HoraInicio = new TimeOnly(8, 0),
                HoraFim = new TimeOnly(18, 0)
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ObterHorariosFuncionamentoAsync(999));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarHorariosFuncionamentoAsync(999, atualizacao));
    }

    [Fact]
    public async Task ObterHorariosFuncionamentoAsyncRetornaHorariosOrdenados()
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
        context.HorariosFuncionamento.AddRange(
            Horario(estabelecimento.Id, DayOfWeek.Wednesday, true, new TimeOnly(8, 0), new TimeOnly(18, 0)),
            Horario(estabelecimento.Id, DayOfWeek.Monday, true, new TimeOnly(8, 0), new TimeOnly(18, 0)));
        await context.SaveChangesAsync();
        var service = new EstabelecimentoService(context);

        var horarios = (await service.ObterHorariosFuncionamentoAsync(estabelecimento.Id)).ToList();

        Assert.Equal(new[] { DayOfWeek.Monday, DayOfWeek.Wednesday }, horarios.Select(h => h.DiaSemana));
    }

    [Fact]
    public async Task AtualizarHorariosRejeitaListaVazia()
    {
        using var context = TestDbContextFactory.Create();
        var service = new EstabelecimentoService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarHorariosFuncionamentoAsync(1, Array.Empty<AtualizarHorarioFuncionamentoDto>()));
    }

    [Fact]
    public async Task AtualizarHorariosRejeitaDiasDuplicados()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await CriarEstabelecimentoAsync(context);
        var service = new EstabelecimentoService(context);
        var atualizacoes = new[]
        {
            AtualizarHorario(DayOfWeek.Monday, true, new TimeOnly(8, 0), new TimeOnly(12, 0)),
            AtualizarHorario(DayOfWeek.Monday, true, new TimeOnly(13, 0), new TimeOnly(18, 0))
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarHorariosFuncionamentoAsync(estabelecimento.Id, atualizacoes));
    }

    [Fact]
    public async Task AtualizarHorariosRejeitaDiaAtivoSemTodosOsHorarios()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await CriarEstabelecimentoAsync(context);
        var service = new EstabelecimentoService(context);
        var atualizacao = AtualizarHorario(DayOfWeek.Monday, true, null, new TimeOnly(18, 0));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarHorariosFuncionamentoAsync(estabelecimento.Id, new[] { atualizacao }));
    }

    [Theory]
    [InlineData(9, 0, 9, 0)]
    [InlineData(10, 0, 9, 0)]
    public async Task AtualizarHorariosRejeitaHoraFimMenorOuIgualAoInicio(
        int horaInicio,
        int minutoInicio,
        int horaFim,
        int minutoFim)
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await CriarEstabelecimentoAsync(context);
        var service = new EstabelecimentoService(context);
        var atualizacao = AtualizarHorario(
            DayOfWeek.Monday,
            true,
            new TimeOnly(horaInicio, minutoInicio),
            new TimeOnly(horaFim, minutoFim));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AtualizarHorariosFuncionamentoAsync(estabelecimento.Id, new[] { atualizacao }));
    }

    [Fact]
    public async Task AtualizarHorariosZeraHorasQuandoDiaFicaInativo()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await CriarEstabelecimentoAsync(context);
        var existente = Horario(
            estabelecimento.Id,
            DayOfWeek.Monday,
            true,
            new TimeOnly(8, 0),
            new TimeOnly(18, 0));
        context.HorariosFuncionamento.Add(existente);
        await context.SaveChangesAsync();
        var service = new EstabelecimentoService(context);
        var atualizacao = AtualizarHorario(
            DayOfWeek.Monday,
            false,
            new TimeOnly(8, 0),
            new TimeOnly(18, 0));

        var resultado = await service.AtualizarHorariosFuncionamentoAsync(
            estabelecimento.Id,
            new[] { atualizacao });

        var horarioAtualizado = Assert.Single(resultado);
        Assert.False(horarioAtualizado.Ativo);
        Assert.Null(horarioAtualizado.HoraInicio);
        Assert.Null(horarioAtualizado.HoraFim);
        Assert.Null(existente.HoraInicio);
        Assert.Null(existente.HoraFim);
    }

    private static CriarEstabelecimentoDto NovoEstabelecimento(
        string nome = "Minha Loja",
        string slug = "",
        string email = "gestor@exemplo.com")
    {
        return new CriarEstabelecimentoDto
        {
            Nome = nome,
            Slug = slug,
            TelefoneWhatsApp = "11999999999",
            EmailGestor = email,
            SenhaHash = "senha-segura"
        };
    }

    private static async Task<Estabelecimento> CriarEstabelecimentoAsync(AppDbContext context)
    {
        var estabelecimento = new Estabelecimento
        {
            Nome = "Estabelecimento",
            Slug = "estabelecimento",
            EmailGestor = "gestor@exemplo.com"
        };
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();
        return estabelecimento;
    }

    private static HorarioFuncionamento Horario(
        int estabelecimentoId,
        DayOfWeek dia,
        bool ativo,
        TimeOnly? inicio,
        TimeOnly? fim)
    {
        return new HorarioFuncionamento
        {
            EstabelecimentoId = estabelecimentoId,
            DiaSemana = dia,
            Ativo = ativo,
            HoraInicio = inicio,
            HoraFim = fim
        };
    }

    private static AtualizarHorarioFuncionamentoDto AtualizarHorario(
        DayOfWeek dia,
        bool ativo,
        TimeOnly? inicio,
        TimeOnly? fim)
    {
        return new AtualizarHorarioFuncionamentoDto
        {
            DiaSemana = dia,
            Ativo = ativo,
            HoraInicio = inicio,
            HoraFim = fim
        };
    }

    private static void AssertHorario(HorarioFuncionamento horario, TimeOnly inicio, TimeOnly fim)
    {
        Assert.True(horario.Ativo);
        Assert.Equal(inicio, horario.HoraInicio);
        Assert.Equal(fim, horario.HoraFim);
    }
}
