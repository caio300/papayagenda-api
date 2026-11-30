using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PapayAgenda.Api.Extensions;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PortfolioController : ControllerBase
    {
        private readonly IPortfolioService _portfolioService;
        private readonly AppDbContext _context;

        public PortfolioController(IPortfolioService portfolioService, AppDbContext context)
        {
            _portfolioService = portfolioService;
            _context = context;
        }

        [HttpGet("estabelecimento/{estabelecimentoId}")]
        public async Task<IActionResult> ObterPorEstabelecimento(int estabelecimentoId)
        {
            var fotos = await _portfolioService.ObterPorEstabelecimentoAsync(estabelecimentoId);
            return Ok(fotos);
        }

        [Authorize]
        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Adicionar(
            [FromForm] int estabelecimentoId,
            IFormFile arquivo,
            [FromForm] int? ordemExibicao)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (estabelecimentoId != 0 && estabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para adicionar fotos em outro estabelecimento."
                });
            }

            if (arquivo == null)
            {
                return BadRequest(new { mensagem = "Envie um arquivo de imagem no campo 'arquivo'." });
            }

            try
            {
                await using var stream = arquivo.OpenReadStream();
                var criada = await _portfolioService.AdicionarFotoAsync(
                    estabelecimentoIdToken.Value,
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

        [Authorize]
        [HttpPatch("{id}/ordem")]
        public async Task<IActionResult> AtualizarOrdem(int id, [FromBody] AtualizarOrdemPortfolioDto dto)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            // Ajuste 'PortfolioItens' para o nome exato do DbSet no seu AppDbContext
            var item = await _context.FotosPortfolio
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id);

            if (item == null)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            if (item.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para alterar fotos de outro estabelecimento."
                });
            }

            var atualizada = await _portfolioService.AtualizarOrdemAsync(id, dto.OrdemExibicao);
            if (!atualizada)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            return NoContent();
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Remover(int id)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            // Ajuste 'PortfolioItens' para o nome exato do DbSet no seu AppDbContext
            var item = await _context.FotosPortfolio
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id);

            if (item == null)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            if (item.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para remover fotos de outro estabelecimento."
                });
            }

            var removida = await _portfolioService.RemoverAsync(id);
            if (!removida)
            {
                return NotFound(new { mensagem = "Foto de portfólio não encontrada." });
            }

            return NoContent();
        }
    }
}