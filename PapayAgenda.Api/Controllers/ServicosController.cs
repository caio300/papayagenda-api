using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

        [HttpPost]
        public async Task<IActionResult> Criar([FromBody] CriarServicoDto dto)
        {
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

        [HttpDelete("{id}")]
        public async Task<IActionResult> Remover(int id)
        {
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

        [HttpPost("{id}/imagem")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadImagem(
            int id,
            IFormFile arquivo,
            [FromServices] AppDbContext context,
            [FromServices] IArquivoStorageService storageService)
        {
            if (arquivo == null)
            {
                return BadRequest(new { mensagem = "Envie um arquivo de imagem no campo 'arquivo'." });
            }

            var servico = await context.Servicos.FirstOrDefaultAsync(s => s.Id == id);
            if (servico == null)
            {
                return NotFound(new { mensagem = "Serviço não encontrado." });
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