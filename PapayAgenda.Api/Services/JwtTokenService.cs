using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;

namespace PapayAgenda.Api.Services
{
    public class JwtTokenService : ITokenService
    {
        private readonly IConfiguration _configuration;

        public JwtTokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public (string Token, DateTime ExpiraEm) GerarToken(Estabelecimento estabelecimento)
        {
            var chave = _configuration["Jwt:Key"]
                ?? throw new InvalidOperationException("Chave JWT (Jwt:Key) não configurada.");
            var issuer = _configuration["Jwt:Issuer"] ?? "PapayAgenda";
            var audience = _configuration["Jwt:Audience"] ?? "PapayAgendaClient";
            var horasExpiracao = int.TryParse(_configuration["Jwt:ExpiresInHours"], out var h) ? h : 12;

            var expiraEm = DateTime.UtcNow.AddHours(horasExpiracao);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, estabelecimento.Id.ToString()),
                new("estabelecimentoId", estabelecimento.Id.ToString()),
                new("slug", estabelecimento.Slug),
                new(JwtRegisteredClaimNames.Email, estabelecimento.EmailGestor),
                new(ClaimTypes.Role, "Gestor")
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var tokenDescriptor = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiraEm,
                signingCredentials: credentials
            );

            var tokenString = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
            return (tokenString, expiraEm);
        }
    }
}