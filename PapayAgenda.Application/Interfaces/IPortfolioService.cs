using PapayAgenda.Application.DTOs;

namespace PapayAgenda.Application.Interfaces
{
    public interface IPortfolioService
    {
        Task<IEnumerable<FotoPortfolioDto>> ObterPorEstabelecimentoAsync(int estabelecimentoId);
        Task<FotoPortfolioDto> AdicionarFotoAsync(int estabelecimentoId, Stream conteudo, string nomeArquivoOriginal, int? ordemExibicao);
        Task<bool> AtualizarOrdemAsync(int id, int novaOrdem);
        Task<bool> RemoverAsync(int id);
    }
}