using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Tests.Helpers;

internal static class SchedulingTestData
{
    public static DateTime SegundaFeira => new(2026, 1, 5);

    public static async Task<Estabelecimento> AdicionarEstabelecimentoAsync(
        AppDbContext context,
        bool criarHorario = true)
    {
        var estabelecimento = new Estabelecimento
        {
            Nome = "Estabelecimento de teste",
            Slug = "estabelecimento-de-teste",
            EmailGestor = "gestor@exemplo.com"
        };
        context.Estabelecimentos.Add(estabelecimento);
        await context.SaveChangesAsync();

        if (criarHorario)
        {
            context.HorariosFuncionamento.Add(new HorarioFuncionamento
            {
                EstabelecimentoId = estabelecimento.Id,
                DiaSemana = DayOfWeek.Monday,
                Ativo = true,
                HoraInicio = new TimeOnly(8, 0),
                HoraFim = new TimeOnly(18, 0)
            });
            await context.SaveChangesAsync();
        }

        return estabelecimento;
    }

    public static async Task<Servico> AdicionarServicoAsync(
        AppDbContext context,
        int estabelecimentoId,
        int duracaoMinutos = 30,
        decimal preco = 50,
        bool eBrindeOuIncluso = false)
    {
        var servico = new Servico
        {
            Nome = "Serviço de teste",
            EstabelecimentoId = estabelecimentoId,
            DuracaoMinutos = duracaoMinutos,
            Preco = preco,
            EBrindeOuIncluso = eBrindeOuIncluso
        };
        context.Servicos.Add(servico);
        await context.SaveChangesAsync();
        return servico;
    }

    public static async Task<Agendamento> AdicionarAgendamentoAsync(
        AppDbContext context,
        int estabelecimentoId,
        DateTime inicio,
        StatusAgendamento status,
        params Servico[] servicos)
    {
        var agendamento = new Agendamento
        {
            ClienteNome = "Cliente de teste",
            ClienteTelefone = "11999999999",
            EstabelecimentoId = estabelecimentoId,
            DataHoraInicio = inicio,
            DataHoraFim = inicio.AddMinutes(servicos.Sum(servico => servico.DuracaoMinutos)),
            Status = status,
            Servicos = servicos.ToList()
        };
        context.Agendamentos.Add(agendamento);
        await context.SaveChangesAsync();
        return agendamento;
    }

    public static async Task<BloqueioAgenda> AdicionarBloqueioAsync(
        AppDbContext context,
        int estabelecimentoId,
        DateTime inicio,
        DateTime fim)
    {
        var bloqueio = new BloqueioAgenda
        {
            EstabelecimentoId = estabelecimentoId,
            DataHoraInicio = inicio,
            DataHoraFim = fim
        };
        context.BloqueiosAgenda.Add(bloqueio);
        await context.SaveChangesAsync();
        return bloqueio;
    }
}
