namespace PapayAgenda.Application.DTOs
{
    public class FotoPortfolioDto
    {
        public int Id { get; set; }
        public int EstabelecimentoId { get; set; }
        public string UrlImagem { get; set; } = string.Empty;
        public int OrdemExibicao { get; set; }
        public DateTime CriadoEm { get; set; }
    }

    public class AtualizarOrdemPortfolioDto
    {
        public int OrdemExibicao { get; set; }
    }
}