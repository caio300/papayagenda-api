using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using PapayAgenda.Tests.Infrastructure;
using Xunit;

namespace PapayAgenda.Tests.Integration;

public class ResumoFinanceiroIntegrationTests
{
    [Fact]
    public async Task ResumoFinanceiroAplicaAutorizacaoIsolamentoEValidacoes()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var outroEstabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        var rota = $"/api/Estabelecimentos/{estabelecimento.Id}/financeiro";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(rota)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, outroEstabelecimento));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(rota)).StatusCode);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        foreach (var estabelecimentoIdInvalido in new[] { 0, -1 })
        {
            using var respostaIdInvalido = await client.GetAsync(
                $"/api/Estabelecimentos/{estabelecimentoIdInvalido}/financeiro");
            Assert.Equal(HttpStatusCode.BadRequest, respostaIdInvalido.StatusCode);

            using var documentoIdInvalido = JsonDocument.Parse(
                await respostaIdInvalido.Content.ReadAsStringAsync());
            Assert.Equal(
                "Identificador de estabelecimento inválido.",
                documentoIdInvalido.RootElement.GetProperty("mensagem").GetString());
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync("/api/Estabelecimentos/999999/financeiro")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync($"{rota}?granularidade=trimestre")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task ResumoFinanceiroCalculaGranularidadesComparacoesMetasEDiasAtivos()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var persisted = await context.Estabelecimentos.SingleAsync(e => e.Id == estabelecimento.Id);
            persisted.MetaMensal = 500m;
            await context.SaveChangesAsync();
        }

        var servico = await IntegrationTestData.AdicionarServicoAsync(
            factory,
            estabelecimento.Id,
            nome: "Corte");
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 5, 9, 0, 0),
            StatusAgendamento.Confirmado,
            "+55 (11) 91111-1111",
            100m);
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 6, 9, 0, 0),
            StatusAgendamento.Concluido,
            "55 11 91111 1111",
            50m);
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 7, 9, 0, 0),
            StatusAgendamento.Confirmado,
            "22222222222",
            900m,
            StatusCobranca.Expirada);
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 8, 9, 0, 0),
            StatusAgendamento.Cancelado,
            "33333333333",
            700m);
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2026, 1, 9, 9, 0, 0),
            StatusAgendamento.Confirmado,
            "55555555555",
            1000m,
            StatusCobranca.Pendente,
            DateTime.UtcNow.AddMinutes(-1));
        await AdicionarAgendamentoAsync(
            factory,
            estabelecimento.Id,
            servico.Id,
            new DateTime(2025, 12, 31, 9, 0, 0),
            StatusAgendamento.Confirmado,
            "44444444444",
            200m);

        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));
        var rota = $"/api/Estabelecimentos/{estabelecimento.Id}/financeiro";
        var dia = await ObterResumoAsync(client, $"{rota}?granularidade=dia&dataReferencia=2026-01-05");
        var semana = await ObterResumoAsync(client, $"{rota}?granularidade=semana&dataReferencia=2026-01-05");
        var mes = await ObterResumoAsync(client, $"{rota}?granularidade=mes&dataReferencia=2026-01-05");
        var ano = await ObterResumoAsync(client, $"{rota}?granularidade=ano&dataReferencia=2026-01-05");

        Assert.Equal(100m, dia.GetProperty("receitaPeriodo").GetDecimal());
        Assert.Equal(1, dia.GetProperty("totalDiasPeriodo").GetInt32());
        Assert.Equal(150m, semana.GetProperty("receitaPeriodo").GetDecimal());
        Assert.Equal(7, semana.GetProperty("totalDiasPeriodo").GetInt32());
        Assert.Equal(-25m, semana.GetProperty("variacaoPercentualPeriodoAnterior").GetDecimal());
        Assert.Equal(150m, mes.GetProperty("receitaPeriodo").GetDecimal());
        Assert.Equal(200m, mes.GetProperty("receitaPeriodoAnterior").GetDecimal());
        Assert.Equal(-25m, mes.GetProperty("variacaoPercentualPeriodoAnterior").GetDecimal());
        Assert.Equal(31, mes.GetProperty("totalDiasPeriodo").GetInt32());
        Assert.Equal(2, mes.GetProperty("diasAtivos").GetInt32());
        Assert.Equal(500m, mes.GetProperty("metaMensal").GetDecimal());
        Assert.Equal(350m, mes.GetProperty("valorRestanteMeta").GetDecimal());
        Assert.Equal(30m, mes.GetProperty("percentualMetaAtingida").GetDecimal());
        Assert.Equal(1, mes.GetProperty("clientesAtendidos").GetInt32());
        Assert.Equal(1, mes.GetProperty("clientesRecorrentes").GetInt32());
        Assert.Equal(5, mes.GetProperty("atividadesPeriodo").GetArrayLength());
        Assert.Equal(150m, ano.GetProperty("receitaPeriodo").GetDecimal());
        Assert.Equal(200m, ano.GetProperty("receitaPeriodoAnterior").GetDecimal());
        Assert.Equal(-25m, ano.GetProperty("variacaoPercentualPeriodoAnterior").GetDecimal());
        Assert.Equal(365, ano.GetProperty("totalDiasPeriodo").GetInt32());
    }

    [Fact]
    public async Task ResumoFinanceiroTrataReceitaEMetaZeradasSemDivisaoPorZero()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var estabelecimento = await IntegrationTestData.AdicionarEstabelecimentoAsync(factory);
        IntegrationTestData.DefinirToken(client, IntegrationTestData.GerarToken(factory, estabelecimento));

        var resumo = await ObterResumoAsync(
            client,
            $"/api/Estabelecimentos/{estabelecimento.Id}/financeiro?granularidade=mes&dataReferencia=2026-02-01");

        Assert.Equal(0m, resumo.GetProperty("receitaPeriodo").GetDecimal());
        Assert.Equal(0m, resumo.GetProperty("variacaoPercentualPeriodoAnterior").GetDecimal());
        Assert.Equal(0m, resumo.GetProperty("margemPercentual").GetDecimal());
        Assert.Equal(0m, resumo.GetProperty("valorRestanteMeta").GetDecimal());
        Assert.Equal(0m, resumo.GetProperty("percentualMetaAtingida").GetDecimal());
        Assert.Equal(0, resumo.GetProperty("diasAtivos").GetInt32());
        Assert.Equal(28, resumo.GetProperty("totalDiasPeriodo").GetInt32());
    }

    private static async Task<JsonElement> ObterResumoAsync(HttpClient client, string rota)
    {
        using var response = await client.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static async Task AdicionarAgendamentoAsync(
        CustomWebApplicationFactory factory,
        int estabelecimentoId,
        int servicoId,
        DateTime inicio,
        StatusAgendamento status,
        string telefone,
        decimal valor,
        StatusCobranca? statusCobranca = null,
        DateTime? pagamentoExpiraEmUtc = null)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var servico = await context.Servicos.SingleAsync(s => s.Id == servicoId);
        context.Agendamentos.Add(new Agendamento
        {
            EstabelecimentoId = estabelecimentoId,
            ClienteNome = $"Cliente {telefone}",
            ClienteTelefone = telefone,
            DataHoraInicio = inicio,
            DataHoraFim = inicio.AddMinutes(servico.DuracaoMinutos),
            ValorTotal = valor,
            Status = status,
            StatusCobrancaPagamento = statusCobranca,
            PagamentoExpiraEmUtc = pagamentoExpiraEmUtc,
            Servicos = new List<Servico> { servico }
        });
        await context.SaveChangesAsync();
    }
}
