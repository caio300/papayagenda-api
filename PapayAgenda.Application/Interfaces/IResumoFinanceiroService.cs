using PapayAgenda.Application.DTOs;

namespace PapayAgenda.Application.Interfaces;

public interface IResumoFinanceiroService
{
    Task<ResumoFinanceiroDto?> ObterResumoAsync(
        int estabelecimentoId,
        int estabelecimentoIdSolicitante,
        string granularidade,
        DateOnly? dataReferencia,
        CancellationToken cancellationToken = default);
}
