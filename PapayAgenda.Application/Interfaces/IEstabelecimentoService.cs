using PapayAgenda.Application.DTOs;

namespace PapayAgenda.Application.Interfaces
{
    public interface IEstabelecimentoService
    {
        Task<EstabelecimentoDto> CriarAsync(CriarEstabelecimentoDto dto);
        Task<IEnumerable<EstabelecimentoDto>> ObterTodosAsync();
        Task<EstabelecimentoDto?> ObterPorSlugAsync(string slug);
        Task<IEnumerable<HorarioFuncionamentoDto>> ObterHorariosFuncionamentoAsync(int estabelecimentoId);
        Task<IEnumerable<HorarioFuncionamentoDto>> AtualizarHorariosFuncionamentoAsync(
            int estabelecimentoId,
            IEnumerable<AtualizarHorarioFuncionamentoDto> horarios);
    }
}