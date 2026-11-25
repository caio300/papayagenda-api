using Microsoft.AspNetCore.Mvc;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;

namespace PapayAgenda.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PortfolioController : ControllerBase
    {
        private readonly IPortfolioService _portfolioService;

        public PortfolioController(IPortfolioService portfolioService)
        {
            _portfolioService = portfolioService;
        }

        [HttpGet("estabelecimento/{estabelecimentoId}")]
        public async Task<IActionResult> ObterPorEstabelecimento(int estabelecimentoId)
        {
            var fotos = await _portfolioService.ObterPorEstabelecimentoAsync(estabelecimentoId);
            return Ok(fotos);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Adicionar(
            [FromForm] int estabelecimentoId,
            IFormFile arquivo,
            [FromForm] int? ordemExibicao)
        {
            if (arquivo == null)
            {
                return BadRequest(new { mensagem = "Envie um arquivo de imagem no campo 'arquivo'." });
            }

            try
            {
                await using var stream = arquivo.OpenReadStream();
                var criada = await _portfolioService.AdicionarFotoAsync(
                    estabelecimentoId,
                    stream,
                    arquivo.FileName,
                    ordemExibicao);

                return CreatedAtAction(
                    nameof(ObterPorEstabelecimento),
                    new { estabelecimentoId = criada.EstabelecimentoId },
                    criada);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [HttpPatch("{id}/ordem")]
        public async Task<IActionResult> AtualizarOrdem(int id, [FromBody] AtualizarOrdemPortfolioDto dto)
        {
            var atualizada = await _portfolioService.AtualizarOrdemAsync(id, dto.OrdemExibicao);
            if (!atualizada)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Remover(int id)
        {
            var removida = await _portfolioService.RemoverAsync(id);
            if (!removida)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            return NoContent();
        }
    }
}