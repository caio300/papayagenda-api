namespace PapayAgenda.Domain.Entities
{
    public class FotoPortfolio
    {
        public int Id { get; set; }
        public int EstabelecimentoId { get; set; }
        public string UrlImagem { get; set; } = string.Empty;
        public int OrdemExibicao { get; set; }
        public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

        public Estabelecimento Estabelecimento { get; set; } = null!;
    }
}