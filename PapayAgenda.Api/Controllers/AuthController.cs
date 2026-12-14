using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ITokenService _tokenService;
        private readonly PasswordHasher<Estabelecimento> _passwordHasher = new();

        public AuthController(AppDbContext context, ITokenService tokenService)
        {
            _context = context;
            _tokenService = tokenService;
        }

        [HttpPost("login")]
        [EnableRateLimiting("LoginPolicy")]
        public async Task<IActionResult> Login([FromBody] LoginEstabelecimentoDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.EmailGestor) || string.IsNullOrWhiteSpace(dto.Senha))
            {
                return BadRequest(new { mensagem = "Informe e-mail e senha." });
            }

            var emailNormalizado = dto.EmailGestor.Trim().ToLowerInvariant();

            var estabelecimento = await _context.Estabelecimentos
                .FirstOrDefaultAsync(e => e.EmailGestor.ToLower() == emailNormalizado);

            if (estabelecimento == null || !estabelecimento.Ativo)
            {
                return Unauthorized(new { mensagem = "Credenciais inválidas." });
            }

            var resultadoSenha = _passwordHasher.VerifyHashedPassword(
                estabelecimento,
                estabelecimento.SenhaHash,
                dto.Senha);

            if (resultadoSenha == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { mensagem = "Credenciais inválidas." });
            }

            var (token, expiraEm) = _tokenService.GerarToken(estabelecimento);

            return Ok(new RespostaLoginDto
            {
                Token = token,
                ExpiraEm = expiraEm,
                EstabelecimentoId = estabelecimento.Id,
                Nome = estabelecimento.Nome,
                Slug = estabelecimento.Slug,
                FotoPerfilUrl = estabelecimento.FotoPerfilUrl
            });
        }
    }
}