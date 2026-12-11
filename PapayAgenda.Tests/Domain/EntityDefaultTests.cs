using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using Xunit;

namespace PapayAgenda.Tests.Domain;

public class EntityDefaultTests
{
    [Fact]
    public void AgendamentoStartsPendingWithNoSentReminderOrServices()
    {
        var agendamento = new Agendamento();

        Assert.Equal(StatusAgendamento.Pendente, agendamento.Status);
        Assert.False(agendamento.Lembrete24hEnviado);
        Assert.NotNull(agendamento.Servicos);
        Assert.Empty(agendamento.Servicos);
    }

    [Fact]
    public void EstabelecimentoStartsActiveWithEmptyCollections()
    {
        var estabelecimento = new Estabelecimento();

        Assert.True(estabelecimento.Ativo);
        Assert.NotNull(estabelecimento.Servicos);
        Assert.Empty(estabelecimento.Servicos);
        Assert.NotNull(estabelecimento.Agendamentos);
        Assert.Empty(estabelecimento.Agendamentos);
        Assert.NotNull(estabelecimento.HorariosFuncionamento);
        Assert.Empty(estabelecimento.HorariosFuncionamento);
    }

    [Fact]
    public void FotoPortfolioStartsWithDisplayOrderOne()
    {
        var foto = new FotoPortfolio();

        Assert.Equal(1, foto.OrdemExibicao);
    }

    [Fact]
    public void ServicoStartsWithExpectedDefaults()
    {
        var servico = new Servico();

        Assert.True(servico.Ativo);
        Assert.False(servico.EBrindeOuIncluso);
        Assert.Equal(1, servico.OrdemExibicao);
    }

    [Fact]
    public void StatusAgendamentoHasExpectedNumericValues()
    {
        Assert.Equal(0, (int)StatusAgendamento.Pendente);
        Assert.Equal(1, (int)StatusAgendamento.Confirmado);
        Assert.Equal(2, (int)StatusAgendamento.Cancelado);
        Assert.Equal(3, (int)StatusAgendamento.Concluido);
    }
}
