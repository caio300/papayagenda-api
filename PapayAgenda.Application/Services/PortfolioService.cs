using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Application.Services
{
    public class PortfolioService : IPortfolioService
    {
        private readonly AppDbContext _context;
        private readonly IArquivoStorageService _storageService;

        public PortfolioService(AppDbContext context, IArquivoStorageService storageService)
        {
            _context = context;
            _storageService = storageService;
        }

        public async Task<IEnumerable<FotoPortfolioDto>> ObterPorEstabelecimentoAsync(int estabelecimentoId)
        {
            return await _context.FotosPortfolio
                .AsNoTracking()
                .Where(f => f.EstabelecimentoId == estabelecimentoId)
                .OrderBy(f => f.OrdemExibicao)
                .ThenBy(f => f.Id)
                .Select(f => new FotoPortfolioDto
                {
                    Id = f.Id,
                    EstabelecimentoId = f.EstabelecimentoId,
                    UrlImagem = f.UrlImagem,
                    OrdemExibicao = f.OrdemExibicao,
                    CriadoEm = f.CriadoEm
                })
                .ToListAsync();
        }

        public async Task<FotoPortfolioDto> AdicionarFotoAsync(
            int estabelecimentoId,
            Stream conteudo,
            string nomeArquivoOriginal,
            int? ordemExibicao)
        {
            var existeEstabelecimento = await _context.Estabelecimentos
                .AsNoTracking()
                .AnyAsync(e => e.Id == estabelecimentoId);

            if (!existeEstabelecimento)
            {
                throw new InvalidOperationException("Estabelecimento não encontrado.");
            }

            var proximaOrdem = ordemExibicao ?? (await _context.FotosPortfolio
                .Where(f => f.EstabelecimentoId == estabelecimentoId)
                .Select(f => (int?)f.OrdemExibicao)
                .MaxAsync() ?? 0) + 1;

            var urlImagem = await _storageService.SalvarImagemAsync(
                conteudo,
                nomeArquivoOriginal,
                $"portfolio/estabelecimento-{estabelecimentoId}");

            var foto = new FotoPortfolio
            {
                EstabelecimentoId = estabelecimentoId,
                UrlImagem = urlImagem,
                OrdemExibicao = proximaOrdem,
                CriadoEm = DateTime.UtcNow
            };

            _context.FotosPortfolio.Add(foto);
            await _context.SaveChangesAsync();

            return new FotoPortfolioDto
            {
                Id = foto.Id,
                EstabelecimentoId = foto.EstabelecimentoId,
                UrlImagem = foto.UrlImagem,
                OrdemExibicao = foto.OrdemExibicao,
                CriadoEm = foto.CriadoEm
            };
        }

        public async Task<bool> AtualizarOrdemAsync(int id, int novaOrdem)
        {
            var foto = await _context.FotosPortfolio.FirstOrDefaultAsync(f => f.Id == id);
            if (foto == null)
            {
                return false;
            }

            foto.OrdemExibicao = novaOrdem;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoverAsync(int id)
        {
            var foto = await _context.FotosPortfolio.FirstOrDefaultAsync(f => f.Id == id);
            if (foto == null)
            {
                return false;
            }

            await _storageService.RemoverImagemAsync(foto.UrlImagem);
            _context.FotosPortfolio.Remove(foto);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}