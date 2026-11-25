using PapayAgenda.Application.Interfaces;

namespace PapayAgenda.Api.Services
{
    public class LocalArquivoStorageService : IArquivoStorageService
    {
        private static readonly HashSet<string> ExtensoesPermitidas = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        private const long TamanhoMaximoBytes = 5 * 1024 * 1024; // 5 MB

        private readonly IWebHostEnvironment _env;

        public LocalArquivoStorageService(IWebHostEnvironment env)
        {
            _env = env;
        }

        public async Task<string> SalvarImagemAsync(Stream conteudo, string nomeArquivoOriginal, string subpasta)
        {
            if (conteudo == null || conteudo.Length == 0)
            {
                throw new InvalidOperationException("O arquivo de imagem está vazio.");
            }

            if (conteudo.Length > TamanhoMaximoBytes)
            {
                throw new InvalidOperationException("A imagem excede o limite de 5 MB.");
            }

            var extensao = Path.GetExtension(nomeArquivoOriginal);
            if (string.IsNullOrWhiteSpace(extensao) || !ExtensoesPermitidas.Contains(extensao))
            {
                throw new InvalidOperationException("Formato de imagem inválido. Use JPG, JPEG, PNG ou WEBP.");
            }

            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var pastaDestino = Path.Combine(webRoot, "uploads", subpasta);
            Directory.CreateDirectory(pastaDestino);

            var nomeArquivoUnico = $"{Guid.NewGuid():N}{extensao.ToLowerInvariant()}";
            var caminhoCompleto = Path.Combine(pastaDestino, nomeArquivoUnico);

            await using var arquivoStream = new FileStream(caminhoCompleto, FileMode.Create);
            conteudo.Position = 0;
            await conteudo.CopyToAsync(arquivoStream);

            return $"/uploads/{subpasta.Trim('/')}/{nomeArquivoUnico}";
        }

        public Task RemoverImagemAsync(string? urlOuCaminhoRelativo)
        {
            if (string.IsNullOrWhiteSpace(urlOuCaminhoRelativo))
            {
                return Task.CompletedTask;
            }

            var caminhoLimpo = urlOuCaminhoRelativo.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var caminhoCompleto = Path.Combine(webRoot, caminhoLimpo);

            if (File.Exists(caminhoCompleto))
            {
                File.Delete(caminhoCompleto);
            }

            return Task.CompletedTask;
        }
    }
}