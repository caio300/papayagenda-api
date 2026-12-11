namespace PapayAgenda.Application.DTOs
{
    public class AtualizarHorarioFuncionamentoDto
    {
        public DayOfWeek DiaSemana { get; set; }
        public bool Ativo { get; set; }
        public TimeOnly? HoraInicio { get; set; }
        public TimeOnly? HoraFim { get; set; }
    }
}