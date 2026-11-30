namespace PapayAgenda.Application.DTOs
{
    public class LoginEstabelecimentoDto
    {
        public string EmailGestor { get; set; } = string.Empty;
        public string Senha { get; set; } = string.Empty;
    }

    public class RespostaLoginDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiraEm { get; set; }
        public int EstabelecimentoId { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? FotoPerfilUrl { get; set; }
    }
}