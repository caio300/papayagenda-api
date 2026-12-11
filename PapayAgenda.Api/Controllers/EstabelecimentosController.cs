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
    public class EstabelecimentosController : ControllerBase
    {
        private readonly IEstabelecimentoService _estabelecimentoService;

        public EstabelecimentosController(IEstabelecimentoService estabelecimentoService)
        {
            _estabelecimentoService = estabelecimentoService;
        }

        [HttpPost]
        public async Task<IActionResult> Criar([FromBody] CriarEstabelecimentoDto dto)
        {
            try
            {
                var resultado = await _estabelecimentoService.CriarAsync(dto);
                return CreatedAtAction(nameof(ObterPorSlug), new { slug = resultado.Slug }, resultado);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> ObterTodos()
        {
            var estabelecimentos = await _estabelecimentoService.ObterTodosAsync();
            return Ok(estabelecimentos);
        }

        [HttpGet("{slug}")]
        public async Task<IActionResult> ObterPorSlug(string slug)
        {
            var estabelecimento = await _estabelecimentoService.ObterPorSlugAsync(slug);
            if (estabelecimento == null)
            {
                return NotFound(new { mensagem = "Estabelecimento não encontrado." });
            }

            return Ok(estabelecimento);
        }

        [Authorize]
        [HttpPost("{id}/foto-perfil")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadFotoPerfil(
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

            if (id != estabelecimentoIdToken.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para alterar a foto de perfil de outro estabelecimento."
                });
            }

            if (arquivo == null)
            {
                return BadRequest(new { mensagem = "Envie um arquivo de imagem no campo 'arquivo'." });
            }

            var estabelecimento = await context.Estabelecimentos.FirstOrDefaultAsync(e => e.Id == id);
            if (estabelecimento == null)
            {
                return NotFound(new { mensagem = "Estabelecimento não encontrado." });
            }

            try
            {
                await storageService.RemoverImagemAsync(estabelecimento.FotoPerfilUrl);
                await using var stream = arquivo.OpenReadStream();
                estabelecimento.FotoPerfilUrl = await storageService.SalvarImagemAsync(
                    stream,
                    arquivo.FileName,
                    $"perfil/estabelecimento-{estabelecimento.Id}");

                await context.SaveChangesAsync();
                return Ok(new { estabelecimento.Id, estabelecimento.FotoPerfilUrl });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }

        [HttpGet("{estabelecimentoId:int}/horarios-funcionamento")]
        public async Task<IActionResult> ObterHorariosFuncionamento(int estabelecimentoId)
        {
            try
            {
                var horarios = await _estabelecimentoService.ObterHorariosFuncionamentoAsync(estabelecimentoId);
                return Ok(horarios);
            }
            catch (InvalidOperationException ex)
            {
                return NotFound(new { mensagem = ex.Message });
            }
        }

        [Authorize]
        [HttpPut("{estabelecimentoId:int}/horarios-funcionamento")]
        public async Task<IActionResult> AtualizarHorariosFuncionamento(
            int estabelecimentoId,
            [FromBody] List<AtualizarHorarioFuncionamentoDto> horarios)
        {
            var estabelecimentoIdToken = User.ObterEstabelecimentoId();
            if (estabelecimentoIdToken == null)
            {
                return Unauthorized(new { mensagem = "Token inválido ou sem identificação de estabelecimento." });
            }

            if (estabelecimentoIdToken.Value != estabelecimentoId)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mensagem = "Você não tem permissão para alterar os horários de outro estabelecimento."
                });
            }

            try
            {
                var atualizados = await _estabelecimentoService.AtualizarHorariosFuncionamentoAsync(estabelecimentoId, horarios);
                return Ok(atualizados);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { mensagem = ex.Message });
            }
        }
    }
}