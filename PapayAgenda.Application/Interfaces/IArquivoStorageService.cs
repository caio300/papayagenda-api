namespace PapayAgenda.Application.Interfaces
{
    public interface IArquivoStorageService
    {
        Task<string> SalvarImagemAsync(Stream conteudo, string nomeArquivoOriginal, string subpasta);
        Task RemoverImagemAsync(string? urlOuCaminhoRelativo);
    }
}