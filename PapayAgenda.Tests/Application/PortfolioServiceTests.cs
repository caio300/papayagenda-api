using Microsoft.EntityFrameworkCore;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Services;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;
using PapayAgenda.Tests.Helpers;
using Xunit;

namespace PapayAgenda.Tests.Application;

public class PortfolioServiceTests
{
    [Fact]
    public async Task ObterPorEstabelecimentoAsyncFiltraEOrdenaPorOrdemEId()
    {
        using var context = TestDbContextFactory.Create();
        var primeiroEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var segundoEstabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context, criarHorario: false);
        context.FotosPortfolio.AddRange(
            CriarFoto(30, primeiroEstabelecimento.Id, "/30.jpg", 1),
            CriarFoto(10, primeiroEstabelecimento.Id, "/10.jpg", 1),
            CriarFoto(5, primeiroEstabelecimento.Id, "/5.jpg", 2),
            CriarFoto(1, segundoEstabelecimento.Id, "/outro.jpg", 1));
        await context.SaveChangesAsync();
        var service = new PortfolioService(context, new FakeArquivoStorageService());

        var resultado = (await service.ObterPorEstabelecimentoAsync(primeiroEstabelecimento.Id)).ToList();

        Assert.Equal(new[] { 10, 30, 5 }, resultado.Select(foto => foto.Id));
        Assert.Equal(new[] { "/10.jpg", "/30.jpg", "/5.jpg" }, resultado.Select(foto => foto.UrlImagem));
    }

    [Fact]
    public async Task AdicionarFotoAsyncRejeitaEstabelecimentoInexistenteSemChamarStorage()
    {
        using var context = TestDbContextFactory.Create();
        var storage = new FakeArquivoStorageService();
        var service = new PortfolioService(context, storage);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AdicionarFotoAsync(999, new MemoryStream(new byte[] { 1 }), "foto.png", null));

        Assert.Equal(0, storage.QuantidadeSalvamentos);
    }

    [Fact]
    public async Task AdicionarFotoAsyncCalculaProximaOrdemEUsaStorage()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        context.FotosPortfolio.AddRange(
            CriarFoto(0, estabelecimento.Id, "/existente-2.jpg", 2),
            CriarFoto(0, estabelecimento.Id, "/existente-7.jpg", 7));
        await context.SaveChangesAsync();
        var storage = new FakeArquivoStorageService { UrlImagemSalva = "/uploads/nova.jpg" };
        var conteudo = new MemoryStream(new byte[] { 1, 2, 3 });
        var service = new PortfolioService(context, storage);

        var resultado = await service.AdicionarFotoAsync(
            estabelecimento.Id,
            conteudo,
            "foto-original.jpg",
            null);

        Assert.Equal(8, resultado.OrdemExibicao);
        Assert.Equal("/uploads/nova.jpg", resultado.UrlImagem);
        Assert.Equal(1, storage.QuantidadeSalvamentos);
        Assert.Same(conteudo, storage.UltimoConteudoSalvo);
        Assert.Equal("foto-original.jpg", storage.UltimoNomeArquivo);
        Assert.Equal($"portfolio/estabelecimento-{estabelecimento.Id}", storage.UltimaSubpasta);
        Assert.Equal(8, (await context.FotosPortfolio.SingleAsync(f => f.Id == resultado.Id)).OrdemExibicao);
    }

    [Fact]
    public async Task AdicionarFotoAsyncMantemOrdemExplicita()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        context.FotosPortfolio.Add(CriarFoto(0, estabelecimento.Id, "/existente.jpg", 10));
        await context.SaveChangesAsync();
        var storage = new FakeArquivoStorageService();
        var service = new PortfolioService(context, storage);

        var resultado = await service.AdicionarFotoAsync(
            estabelecimento.Id,
            new MemoryStream(new byte[] { 1 }),
            "foto.webp",
            3);

        Assert.Equal(3, resultado.OrdemExibicao);
    }

    [Fact]
    public async Task AtualizarOrdemAsyncRetornaFalseQuandoFotoNaoExiste()
    {
        using var context = TestDbContextFactory.Create();
        var service = new PortfolioService(context, new FakeArquivoStorageService());

        Assert.False(await service.AtualizarOrdemAsync(999, 4));
    }

    [Fact]
    public async Task AtualizarOrdemAsyncPersisteNovaOrdem()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var foto = CriarFoto(0, estabelecimento.Id, "/foto.jpg", 1);
        context.FotosPortfolio.Add(foto);
        await context.SaveChangesAsync();
        var service = new PortfolioService(context, new FakeArquivoStorageService());

        Assert.True(await service.AtualizarOrdemAsync(foto.Id, 5));
        Assert.Equal(5, (await context.FotosPortfolio.FindAsync(foto.Id))!.OrdemExibicao);
    }

    [Fact]
    public async Task RemoverAsyncRetornaFalseSemChamarStorageQuandoFotoNaoExiste()
    {
        using var context = TestDbContextFactory.Create();
        var storage = new FakeArquivoStorageService();
        var service = new PortfolioService(context, storage);

        Assert.False(await service.RemoverAsync(999));
        Assert.Empty(storage.ImagensRemovidas);
    }

    [Fact]
    public async Task RemoverAsyncChamaStorageERemoveFoto()
    {
        using var context = TestDbContextFactory.Create();
        var estabelecimento = await SchedulingTestData.AdicionarEstabelecimentoAsync(context);
        var foto = CriarFoto(0, estabelecimento.Id, "/uploads/portfolio/foto.jpg", 1);
        context.FotosPortfolio.Add(foto);
        await context.SaveChangesAsync();
        var storage = new FakeArquivoStorageService();
        var service = new PortfolioService(context, storage);

        Assert.True(await service.RemoverAsync(foto.Id));

        Assert.Equal(new[] { "/uploads/portfolio/foto.jpg" }, storage.ImagensRemovidas);
        Assert.Null(await context.FotosPortfolio.FindAsync(foto.Id));
    }

    private static FotoPortfolio CriarFoto(int id, int estabelecimentoId, string url, int ordem)
    {
        return new FotoPortfolio
        {
            Id = id,
            EstabelecimentoId = estabelecimentoId,
            UrlImagem = url,
            OrdemExibicao = ordem
        };
    }

    private sealed class FakeArquivoStorageService : PapayAgenda.Application.Interfaces.IArquivoStorageService
    {
        public string UrlImagemSalva { get; set; } = "/uploads/portfolio/teste.jpg";
        public int QuantidadeSalvamentos { get; private set; }
        public Stream? UltimoConteudoSalvo { get; private set; }
        public string? UltimoNomeArquivo { get; private set; }
        public string? UltimaSubpasta { get; private set; }
        public List<string?> ImagensRemovidas { get; } = new();

        public Task<string> SalvarImagemAsync(Stream conteudo, string nomeArquivoOriginal, string subpasta)
        {
            QuantidadeSalvamentos++;
            UltimoConteudoSalvo = conteudo;
            UltimoNomeArquivo = nomeArquivoOriginal;
            UltimaSubpasta = subpasta;
            return Task.FromResult(UrlImagemSalva);
        }

        public Task RemoverImagemAsync(string? urlOuCaminhoRelativo)
        {
            ImagensRemovidas.Add(urlOuCaminhoRelativo);
            return Task.CompletedTask;
        }
    }
}
