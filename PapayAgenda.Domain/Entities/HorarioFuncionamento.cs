namespace PapayAgenda.Domain.Entities
{
    public class HorarioFuncionamento
    {
        public int Id { get; set; }
        public int EstabelecimentoId { get; set; }
        public DayOfWeek DiaSemana { get; set; }
        public bool Ativo { get; set; }
        public TimeOnly? HoraInicio { get; set; }
        public TimeOnly? HoraFim { get; set; }

        public Estabelecimento Estabelecimento { get; set; } = null!;
    }
}