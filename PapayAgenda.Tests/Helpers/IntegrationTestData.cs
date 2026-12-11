using System.Net.Http.Headers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Infrastructure;

namespace PapayAgenda.Tests.Helpers;

internal static class IntegrationTestData
{
    public const string Password = "SenhaSegura123!";
    public const string AdminEmail = "admin@papayagenda.tests";

    public static async Task<Estabelecimento> AdicionarEstabelecimentoAsync(
        CustomWebApplicationFactory factory,
        string? email = null,
        bool ativo = true,
        string? fotoPerfilUrl = null)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var estabelecimento = new Estabelecimento
        {
            Nome = "Loja de integração",
            Slug = $"loja-{Guid.NewGuid():N}",
            EmailGestor = email ?? $"gestor-{Guid.NewGuid():N}@papayagenda.tests",
            TelefoneWhatsApp = "11999999999",
            Ativo = ativo,
            FotoPerfilUrl = fotoPerfilUrl
        };
        estabelecimento.SenhaHash = new PasswordHasher<Estabelecimento>()
            .HashPassword(estabelecimento, Password);
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();
        return estabelecimento;
    }

    public static async Task<Servico> AdicionarServicoAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        string nome = "Servico de integracao",
        decimal preco = 50,
        int duracaoMinutos = 30)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var servico = new Servico
        {
            EstabelecimentoId = estabelecimentoId,
            Nome = nome,
            Preco = preco,
            DuracaoMinutos = duracaoMinutos,
            OrdemExibicao = 1,
            Ativo = true
        };
        context.Servicos.Add(servico);
        await context.SaveChangesAsync();
        return servico;
    }

    public static async Task<Agendamento> AdicionarAgendamentoAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        int servicoId,
        DateTime? inicio = null,
        StatusAgendamento status = StatusAgendamento.Pendente)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var servico = await context.Servicos.FindAsync(servicoId)
            ?? throw new InvalidOperationException($"Serviço {servicoId} não encontrado durante o setup do teste.");
        var inicioAgendamento = inicio ?? new DateTime(2026, 1, 5, 9, 0, 0);
        var agendamento = new Agendamento
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = "Cliente de integração",
            ClienteTelefone = "11888888888",
            DataHoraInicio = inicioAgendamento,
            DataHoraFim = inicioAgendamento.AddMinutes(servico.DuracaoMinutos),
            Status = status,
            Servicos = new List<Servico> { servico }
        };
        context.Agendamentos.Add(agendamento);
        await context.SaveChangesAsync();
        return agendamento;
    }

    public static async Task<FotoPortfolio> AdicionarFotoAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        string urlImagem = "/uploads/portfolio/teste.jpg",
        int ordem = 1)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var foto = new FotoPortfolio
        {
            EstabelecimentoId = estabelecimentoId,
            UrlImagem = urlImagem,
            OrdemExibicao = ordem
        };
        context.FotosPortfolio.Add(foto);
        await context.SaveChangesAsync();
        return foto;
    }

    public static async Task<HorarioFuncionamento> AdicionarHorarioAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        DayOfWeek diaSemana,
        bool ativo = true,
        TimeOnly? horaInicio = null,
        TimeOnly? horaFim = null)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var horario = new HorarioFuncionamento
        {
            EstabelecimentoId = estabelecimentoId,
            DiaSemana = diaSemana,
            Ativo = ativo,
            HoraInicio = horaInicio ?? new TimeOnly(8, 0),
            HoraFim = horaFim ?? new TimeOnly(18, 0)
        };
        context.HorariosFuncionamento.Add(horario);
        await context.SaveChangesAsync();
        return horario;
    }

    public static string GerarToken(CustomWebApplicationFactory factory, Estabelecimento estabelecimento)
    {
        using var scope = factory.Services.CreateScope();
        var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
        return tokenService.GerarToken(estabelecimento).Token;
    }

    public static void DefinirToken(HttpClient client, string? token)
    {
        client.DefaultRequestHeaders.Authorization = token == null
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }
}
