using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using PapayAgenda.Api.Services;
using Xunit;

namespace PapayAgenda.Tests.Api;

public class LocalArquivoStorageServiceTests
{
    [Fact]
    public async Task SalvarImagemAsyncRejeitaConteudoNuloOuVazio()
    {
        using var webRoot = new TemporaryWebRoot();
        var service = webRoot.CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SalvarImagemAsync(null!, "foto.jpg", "portfolio"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SalvarImagemAsync(new MemoryStream(), "foto.jpg", "portfolio"));
    }

    [Fact]
    public async Task SalvarImagemAsyncRejeitaArquivoMaiorQueCincoMegabytes()
    {
        using var webRoot = new TemporaryWebRoot();
        var service = webRoot.CreateService();
        using var conteudo = new MemoryStream(new byte[5 * 1024 * 1024 + 1]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SalvarImagemAsync(conteudo, "foto.jpg", "portfolio"));

        Assert.Empty(Directory.GetFiles(webRoot.Path));
    }

    [Theory]
    [InlineData("foto.gif")]
    [InlineData("foto.bmp")]
    [InlineData("foto")]
    public async Task SalvarImagemAsyncRejeitaExtensoesNaoPermitidas(string nomeArquivo)
    {
        using var webRoot = new TemporaryWebRoot();
        var service = webRoot.CreateService();
        using var conteudo = new MemoryStream(new byte[] { 1, 2, 3 });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SalvarImagemAsync(conteudo, nomeArquivo, "portfolio"));

        Assert.Empty(Directory.GetFiles(webRoot.Path));
    }

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".jpeg")]
    [InlineData(".png")]
    [InlineData(".webp")]
    [InlineData(".PNG")]
    public async Task SalvarImagemAsyncSalvaEmUploadsComNomeGuidEExtensaoPermitida(string extensao)
    {
        using var webRoot = new TemporaryWebRoot();
        var service = webRoot.CreateService();
        var bytes = Encoding.UTF8.GetBytes("image-content");
        using var conteudo = new MemoryStream(bytes);

        var url = await service.SalvarImagemAsync(
            conteudo,
            $"original{extensao}",
            "portfolio/estabelecimento-42");

        var extensaoEsperada = extensao.ToLowerInvariant();
        Assert.Matches(
            $@"^/uploads/portfolio/estabelecimento-42/[0-9a-f]{{32}}{extensaoEsperada}$",
            url);

        var caminho = Path.Combine(
            webRoot.Path,
            url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(caminho));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(caminho));
    }

    [Fact]
    public async Task RemoverImagemAsyncApagaArquivoExistente()
    {
        using var webRoot = new TemporaryWebRoot();
        var service = webRoot.CreateService();
        var pasta = Path.Combine(webRoot.Path, "uploads", "portfolio");
        Directory.CreateDirectory(pasta);
        var caminho = Path.Combine(pasta, "foto.jpg");
        await File.WriteAllTextAsync(caminho, "image-content");

        await service.RemoverImagemAsync("/uploads/portfolio/foto.jpg");

        Assert.False(File.Exists(caminho));
    }

    private sealed class TemporaryWebRoot : IDisposable
    {
        public TemporaryWebRoot()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"PapayAgenda.Tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public LocalArquivoStorageService CreateService()
        {
            return new LocalArquivoStorageService(new TestWebHostEnvironment(Path));
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public TestWebHostEnvironment(string webRootPath)
        {
            WebRootPath = webRootPath;
            ContentRootPath = webRootPath;
        }

        public string ApplicationName { get; set; } = "PapayAgenda.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string EnvironmentName { get; set; } = "Testing";
        public string WebRootPath { get; set; }
        public string ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
