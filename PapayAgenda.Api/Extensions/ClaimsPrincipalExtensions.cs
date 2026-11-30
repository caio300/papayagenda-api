using System.Security.Claims;

namespace PapayAgenda.Api.Extensions
{
    public static class ClaimsPrincipalExtensions
    {
        public static int? ObterEstabelecimentoId(this ClaimsPrincipal user)
        {
            var valor = user.FindFirstValue("estabelecimentoId")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(valor, out var id) ? id : null;
        }
    }
}