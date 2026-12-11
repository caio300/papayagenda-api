using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using PapayAgenda.Api.Services;
using PapayAgenda.Domain.Entities;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class JwtTokenServiceTests
{
    [Fact]
    public void GerarTokenLancaExcecaoQuandoChaveNaoEstaConfigurada()
    {
        var configuration = new ConfigurationBuilder().Build();
        var service = new JwtTokenService(configuration);

        Assert.Throws<InvalidOperationException>(() => service.GerarToken(NovoEstabelecimento()));
    }

    [Fact]
    public void GerarTokenIncluiClaimsAdminEExpiracaoFutura()
    {
        var configuration = CriarConfiguracao("admin@exemplo.com");
        var estabelecimento = NovoEstabelecimento();
        estabelecimento.EmailGestor = " ADMIN@EXEMPLO.COM ";
        var service = new JwtTokenService(configuration);

        var resultado = service.GerarToken(estabelecimento);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(resultado.Token);

        Assert.Contains(token.Claims, claim => claim.Type == "estabelecimentoId" && claim.Value == "42");
        Assert.Contains(token.Claims, claim => claim.Type == "slug" && claim.Value == "loja-de-teste");
        Assert.Contains(token.Claims, claim => claim.Type == JwtRegisteredClaimNames.Email && claim.Value == estabelecimento.EmailGestor);
        Assert.Equal("Admin", ObterRole(token));
        Assert.True(resultado.ExpiraEm > DateTime.UtcNow);
        Assert.True(token.ValidTo > DateTime.UtcNow);
    }

    [Fact]
    public void GerarTokenDefineRoleGestorQuandoEmailNaoEstaNaListaAdmin()
    {
        var configuration = CriarConfiguracao("admin@exemplo.com");
        var service = new JwtTokenService(configuration);

        var resultado = service.GerarToken(NovoEstabelecimento());
        var token = new JwtSecurityTokenHandler().ReadJwtToken(resultado.Token);

        Assert.Equal("Gestor", ObterRole(token));
    }

    private static IConfigurationRoot CriarConfiguracao(string emailAdmin)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "PapayAgenda.Tests.JWT.SigningKey.AtLeast32Characters!",
                ["Jwt:Issuer"] = "PapayAgenda.Tests",
                ["Jwt:Audience"] = "PapayAgenda.Tests.Client",
                ["Admin:Emails:0"] = emailAdmin
            })
            .Build();
    }

    private static Estabelecimento NovoEstabelecimento()
    {
        return new Estabelecimento
        {
            Id = 42,
            Slug = "loja-de-teste",
            EmailGestor = "gestor@exemplo.com"
        };
    }

    private static string ObterRole(JwtSecurityToken token)
    {
        var claim = token.Claims.Single(claim =>
            claim.Type == ClaimTypes.Role || claim.Type == "role");
        return claim.Value;
    }
}
