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
    public class ServicosController : ControllerBase
    {
        private readonly IServicoService _servicoService;

        public ServicosController(IServicoService servicoService)
        {
            _servicoService = servicoService;
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Criar([FromBody] CriarServicoDto dto)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            // Garante que o serviço sempre seja criado para o estabelecimento autenticado
            // (ajuste a propriedade conforme o nome no seu CriarServicoDto, ex.: EstabelecimentoId)
            if (dto.EstabelecimentoId != 0 && dto.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para criar serviços em outro estabelecimento."
                });
            }

            dto.EstabelecimentoId = estabelecimentoIdToken.Value;

            try
            {
                var resultado = await _servicoService.CriarAsync(dto);
                return CreatedAtAction(nameof(ObterPorId), new { id = resultado.Id }, resultado);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [HttpGet("estabelecimento/{estabelecimentoId}")]
        public async Task<IActionResult> ObterPorEstabelecimento(int estabelecimentoId)
        {
            var servicos = await _servicoService.ObterPorEstabelecimentoAsync(estabelecimentoId);
            return Ok(servicos);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> ObterPorId(int id)
        {
            var servico = await _servicoService.ObterPorIdAsync(id);
            if (servico == null)
            {
                return NotFound(new { mensagem = "Serviço não encontrado." });
            }

            return Ok(servico);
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

            var servico = await _servicoService.ObterPorIdAsync(id);
            if (servico == null)
            {
                return NotFound(new { mensagem = "Serviço não encontrado." });
            }

            if (servico.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para remover serviços de outro estabelecimento."
                });
            }

            try
            {
                var removido = await _servicoService.RemoverAsync(id);
                if (!removido)
                {
                    return NotFound(new { mensagem = "Serviço não encontrado." });
                }

                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpPost("{id}/imagem")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadImagem(
            int id,
            IFormFile arquivo,
            [FromServices] AppDbContext context,
            [FromServices] IArquivoStorageService storageService)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (arquivo == null)
            {
                return BadRequest(new { mensagem = "Envie um arquivo de imagem no campo 'arquivo'." });
            }

            var servico = await context.Servicos.FirstOrDefaultAsync(s => s.Id == id);
            if (servico == null)
            {
                return NotFound(new { mensagem = "Serviço não encontrado." });
            }

            if (servico.EstabelecimentoId != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para alterar a imagem de outro estabelecimento."
                });
            }

            try
            {
                await storageService.RemoverImagemAsync(servico.ImagemUrl);
                await using var stream = arquivo.OpenReadStream();
                servico.ImagemUrl = await storageService.SalvarImagemAsync(
                    stream,
                    arquivo.FileName,
                    $"servicos/estabelecimento-{servico.EstabelecimentoId}");

                await context.SaveChangesAsync();
                return Ok(new { servico.Id, servico.ImagemUrl });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }
    }
}