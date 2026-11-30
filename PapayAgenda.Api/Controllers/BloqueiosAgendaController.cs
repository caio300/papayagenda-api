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
    public class BloqueiosAgendaController : ControllerBase
    {
        private readonly IBloqueioAgendaService _bloqueioService;
        private readonly AppDbContext _context;

        public BloqueiosAgendaController(IBloqueioAgendaService bloqueioService, AppDbContext context)
        {
            _bloqueioService = bloqueioService;
            _context = context;
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Criar([FromBody] CriarBloqueioAgendaDto dto)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (dto.EstabelecimentoId != 0 && dto.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para criar bloqueios em outro estabelecimento."
                });
            }

            dto.EstabelecimentoId = estabelecimentoIdToken.Value;

            try
            {
                var bloqueio = await _bloqueioService.CriarAsync(dto);
                return Ok(bloqueio);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [HttpGet("estabelecimento/{estabelecimentoId}")]
        public async Task<IActionResult> ObterPorPeriodo(
            int estabelecimentoId,
            [FromQuery] DateTime inicio,
            [FromQuery] DateTime fim)
        {
            try
            {
                var bloqueios = await _bloqueioService.ObterPorPeriodoAsync(estabelecimentoId, inicio, fim);
                return Ok(bloqueios);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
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

            var bloqueio = await _context.BloqueiosAgenda
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id);

            if (bloqueio == null)
            {
                return NotFound(new { mensagem = "Bloqueio não encontrado." });
            }

            if (bloqueio.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para remover bloqueios de outro estabelecimento."
                });
            }

            var removido = await _bloqueioService.RemoverAsync(id);
            if (!removido)
            {
                return NotFound(new { mensagem = "Bloqueio não encontrado." });
            }

            return NoContent();
        }
    }
}