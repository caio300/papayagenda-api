using PapayAgenda.Domain.Entities;

namespace PapayAgenda.Application.Interfaces
{
    public interface ITokenService
    {
        (string Token, DateTime ExpiraEm) GerarToken(Estabelecimento estabelecimento);
    }
}