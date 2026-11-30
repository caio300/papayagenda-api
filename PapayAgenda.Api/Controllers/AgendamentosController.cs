using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PapayAgenda.Api.Extensions;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Enums;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AgendamentosController : ControllerBase
    {
        private readonly IAgendamentoService _agendamentoService;
        private readonly AppDbContext _context;

        public AgendamentosController(IAgendamentoService agendamentoService, AppDbContext context)
        {
            _agendamentoService = agendamentoService;
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> Criar([FromBody] CriarAgendamentoDto dto)
        {
            try
            {
                var resultado = await _agendamentoService.CriarAsync(dto);
                return CreatedAtAction(nameof(ObterPorId), new { id = resultado.Id }, resultado);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpGet("estabelecimento/{estabelecimentoId}")]
        public async Task<IActionResult> ObterPorEstabelecimento(int estabelecimentoId)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (estabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para visualizar agendamentos de outro estabelecimento."
                });
            }

            var agendamentos = await _agendamentoService.ObterPorEstabelecimentoAsync(estabelecimentoId);
            return Ok(agendamentos);
        }

        [Authorize]
        [HttpGet("estabelecimento/{estabelecimentoId}/dia")]
        public async Task<IActionResult> ObterPorDia(
            int estabelecimentoId,
            [FromQuery] DateOnly data,
            [FromQuery] StatusAgendamento? status = null)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (estabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para visualizar a agenda de outro estabelecimento."
                });
            }

            var agendamentos = await _agendamentoService.ObterPorDiaAsync(estabelecimentoId, data, status);
            return Ok(agendamentos);
        }

        [HttpGet("estabelecimento/{estabelecimentoId}/resumo-mensal")]
        public async Task<IActionResult> ObterResumoMensal(
            int estabelecimentoId,
            [FromQuery] int ano,
            [FromQuery] int mes)
        {
            try
            {
                var resumo = await _agendamentoService.ObterResumoMensalAsync(estabelecimentoId, ano, mes);
                return Ok(resumo);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpGet("{id}")]
        public async Task<IActionResult> ObterPorId(int id)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            var entidade = await _context.Agendamentos
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (entidade == null)
            {
                return NotFound(new { mensagem = "Agendamento não encontrado." });
            }

            if (entidade.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para acessar agendamentos de outro estabelecimento."
                });
            }

            var agendamento = await _agendamentoService.ObterPorIdAsync(id);
            if (agendamento == null)
            {
                return NotFound(new { mensagem = "Agendamento não encontrado." });
            }

            return Ok(agendamento);
        }

        [Authorize]
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> AtualizarStatus(int id, [FromBody] AtualizarStatusAgendamentoDto dto)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            var entidade = await _context.Agendamentos
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (entidade == null)
            {
                return NotFound(new { mensagem = "Agendamento não encontrado." });
            }

            if (entidade.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para alterar agendamentos de outro estabelecimento."
                });
            }

            try
            {
                var agendamento = await _agendamentoService.AtualizarStatusAsync(id, dto.NovoStatus);
                if (agendamento == null)
                {
                    return NotFound(new { mensagem = "Agendamento não encontrado." });
                }

                return Ok(agendamento);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpPatch("{id}/remarcar")]
        public async Task<IActionResult> Remarcar(int id, [FromBody] RemarcarAgendamentoDto dto)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            var entidade = await _context.Agendamentos
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (entidade == null)
            {
                return NotFound(new { mensagem = "Agendamento não encontrado." });
            }

            if (entidade.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para remarcar agendamentos de outro estabelecimento."
                });
            }

            try
            {
                var agendamento = await _agendamentoService.RemarcarAsync(id, dto.NovaDataHoraInicio);
                if (agendamento == null)
                {
                    return NotFound(new { mensagem = "Agendamento não encontrado." });
                }

                return Ok(agendamento);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpPost("manual")]
        public async Task<IActionResult> CriarManual([FromBody] CriarAgendamentoManualDto dto)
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
                    mensagem = "Você não tem permissão para criar agendamentos em outro estabelecimento."
                });
            }

            dto.EstabelecimentoId = estabelecimentoIdToken.Value;

            try
            {
                var resultado = await _agendamentoService.CriarManualAsync(dto);
                return CreatedAtAction(nameof(ObterPorId), new { id = resultado.Id }, resultado);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }
    }
}