using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PapayAgenda.Api.Extensions;
using PapayAgenda.Application.Interfaces;

namespace PapayAgenda.Api.Controllers;

[ApiController]
[Route("api/Estabelecimentos/{estabelecimentoId:int}/financeiro")]
[Authorize]
[Produces("application/json")]
public sealed class FinanceiroController(IResumoFinanceiroService resumoFinanceiroService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObterResumo(
        int estabelecimentoId,
        [FromQuery] string granularidade = "mes",
        [FromQuery] DateOnly? dataReferencia = null,
        CancellationToken cancellationToken = default)
    {
        var estabelecimentoIdSolicitante = User.ObterEstabelecimentoId();
        if (!estabelecimentoIdSolicitante.HasValue)
        {
            return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
        }

        try
        {
            var resumo = await resumoFinanceiroService.ObterResumoAsync(
                estabelecimentoId,
                estabelecimentoIdSolicitante.Value,
                granularidade,
                dataReferencia,
                cancellationToken);

            return resumo is null
                ? NotFound(new { mensagem = "Estabelecimento não encontrado." })
                : Ok(resumo);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }
}
