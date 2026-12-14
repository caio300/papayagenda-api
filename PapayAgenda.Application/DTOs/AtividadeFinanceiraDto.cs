namespace PapayAgenda.Application.DTOs;

/// <summary>Representa um agendamento exibido nas atividades financeiras do período.</summary>
public sealed record AtividadeFinanceiraDto(
    DateTimeOffset DataHora,
    string Cliente,
    string Servico,
    decimal Valor,
    string Status);
