using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using PapayAgenda.Application.DTOs;
using PapayAgenda.Application.Interfaces;
using PapayAgenda.Domain.Entities;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Application.Services
{
    public class EstabelecimentoService : IEstabelecimentoService
    {
        private readonly AppDbContext _context;

        private readonly PasswordHasher<Estabelecimento> _passwordHasher = new();

        public EstabelecimentoService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<EstabelecimentoDto> CriarAsync(CriarEstabelecimentoDto dto)
        {
            var slugBase = string.IsNullOrWhiteSpace(dto.Slug) ? dto.Nome : dto.Slug;
            var slugTratado = GerarSlugValido(slugBase);

            var slugExistente = await _context.Estabelecimentos
                .AnyAsync(e => e.Slug == slugTratado);

            if (slugExistente)
            {
                throw new InvalidOperationException($"O slug '{slugTratado}' já está em uso por outro estabelecimento.");
            }

            var emailNormalizado = dto.EmailGestor.Trim().ToLowerInvariant();

            var emailExistente = await _context.Estabelecimentos
                .AnyAsync(e => e.EmailGestor.ToLower() == emailNormalizado);

            if (emailExistente)
            {
                throw new InvalidOperationException("Já existe um estabelecimento cadastrado com este e-mail.");
            }

            if (string.IsNullOrWhiteSpace(dto.SenhaHash) || dto.SenhaHash.Length < 6)
            {
                throw new InvalidOperationException("A senha deve ter pelo menos 6 caracteres.");
            }

            if (dto.PercentualSinal is < 0 or > 100)
            {
                throw new InvalidOperationException("O percentual do sinal deve estar entre 0 e 100.");
            }

            if (dto.MetaMensal < 0)
            {
                throw new InvalidOperationException("A meta mensal não pode ser negativa.");
            }

            var estabelecimento = new Estabelecimento
            {
                Nome = dto.Nome,
                Slug = slugTratado,
                TelefoneWhatsApp = dto.TelefoneWhatsApp,
                EmailGestor = emailNormalizado,
                CriadoEm = DateTime.UtcNow,
                PercentualSinal = dto.PercentualSinal ?? CalculoSinal.PercentualPadrao,
                MetaMensal = dto.MetaMensal,
                HorariosFuncionamento = Enum.GetValues<DayOfWeek>()
                    .Select(dia => dia switch
                    {
                        DayOfWeek.Sunday => new HorarioFuncionamento
                        {
                            DiaSemana = dia,
                            Ativo = false,
                            HoraInicio = null,
                            HoraFim = null
                        },
                        DayOfWeek.Saturday => new HorarioFuncionamento
                        {
                            DiaSemana = dia,
                            Ativo = true,
                            HoraInicio = new TimeOnly(8, 0),
                            HoraFim = new TimeOnly(12, 0)
                        },
                        _ => new HorarioFuncionamento
                        {
                            DiaSemana = dia,
                            Ativo = true,
                            HoraInicio = new TimeOnly(8, 0),
                            HoraFim = new TimeOnly(18, 0)
                        }
                    })
                    .ToList()
            };

            estabelecimento.SenhaHash = _passwordHasher.HashPassword(estabelecimento, dto.SenhaHash);

            _context.Estabelecimentos.Add(estabelecimento);
            await _context.SaveChangesAsync();

            return new EstabelecimentoDto
            {
                Id = estabelecimento.Id,
                Nome = estabelecimento.Nome,
                Slug = estabelecimento.Slug,
                TelefoneWhatsApp = estabelecimento.TelefoneWhatsApp,
                EmailGestor = estabelecimento.EmailGestor,
                FotoPerfilUrl = estabelecimento.FotoPerfilUrl,
                Ativo = estabelecimento.Ativo,
                CriadoEm = estabelecimento.CriadoEm,
                PercentualSinal = estabelecimento.PercentualSinal,
                MetaMensal = estabelecimento.MetaMensal
            };
        }

        public async Task<IEnumerable<EstabelecimentoDto>> ObterTodosAsync()
        {
            return await _context.Estabelecimentos
                .Select(e => new EstabelecimentoDto
                {
                    Id = e.Id,
                    Nome = e.Nome,
                    Slug = e.Slug,
                    TelefoneWhatsApp = e.TelefoneWhatsApp,
                    EmailGestor = e.EmailGestor,
                    FotoPerfilUrl = e.FotoPerfilUrl,
                    Ativo = e.Ativo,
                    CriadoEm = e.CriadoEm,
                    PercentualSinal = e.PercentualSinal,
                    MetaMensal = e.MetaMensal
                })
                .ToListAsync();
        }

        public async Task<EstabelecimentoDto?> ObterPorSlugAsync(string slug)
        {
            var e = await _context.Estabelecimentos
                .FirstOrDefaultAsync(x => x.Slug == slug);

            if (e == null) return null;

            return new EstabelecimentoDto
            {
                Id = e.Id,
                Nome = e.Nome,
                Slug = e.Slug,
                TelefoneWhatsApp = e.TelefoneWhatsApp,
                EmailGestor = e.EmailGestor,
                FotoPerfilUrl = e.FotoPerfilUrl,
                Ativo = e.Ativo,
                CriadoEm = e.CriadoEm,
                PercentualSinal = e.PercentualSinal,
                MetaMensal = e.MetaMensal
            };
        }

        public async Task<IEnumerable<HorarioFuncionamentoDto>> ObterHorariosFuncionamentoAsync(int estabelecimentoId)
        {
            var existe = await _context.Estabelecimentos
                .AsNoTracking()
                .AnyAsync(e => e.Id == estabelecimentoId);

            if (!existe)
            {
                throw new InvalidOperationException($"O estabelecimento com ID {estabelecimentoId} não foi encontrado.");
            }

            var horarios = await _context.HorariosFuncionamento
                .AsNoTracking()
                .Where(h => h.EstabelecimentoId == estabelecimentoId)
                .OrderBy(h => h.DiaSemana)
                .ToListAsync();

            return horarios.Select(h => new HorarioFuncionamentoDto
            {
                Id = h.Id,
                DiaSemana = h.DiaSemana,
                Ativo = h.Ativo,
                HoraInicio = h.HoraInicio,
                HoraFim = h.HoraFim
            }).ToList();
        }

        public async Task<IEnumerable<HorarioFuncionamentoDto>> AtualizarHorariosFuncionamentoAsync(
            int estabelecimentoId,
            IEnumerable<AtualizarHorarioFuncionamentoDto> horarios)
        {
            var listaEntrada = horarios?.ToList() ?? new List<AtualizarHorarioFuncionamentoDto>();

            if (listaEntrada.Count == 0)
            {
                throw new InvalidOperationException("Informe ao menos um dia da semana para atualizar.");
            }

            if (listaEntrada.GroupBy(h => h.DiaSemana).Any(g => g.Count() > 1))
            {
                throw new InvalidOperationException("Não é permitido enviar dias da semana duplicados.");
            }

            foreach (var item in listaEntrada)
            {
                if (item.Ativo)
                {
                    if (!item.HoraInicio.HasValue || !item.HoraFim.HasValue)
                    {
                        throw new InvalidOperationException(
                            $"Informe HoraInicio e HoraFim para o dia {item.DiaSemana} quando ele estiver ativo.");
                    }

                    if (item.HoraFim.Value <= item.HoraInicio.Value)
                    {
                        throw new InvalidOperationException(
                            $"No dia {item.DiaSemana}, a hora de término deve ser maior que a hora de início.");
                    }
                }
            }

            var existentes = await _context.HorariosFuncionamento
                .Where(h => h.EstabelecimentoId == estabelecimentoId)
                .ToListAsync();

            if (existentes.Count == 0)
            {
                var estExiste = await _context.Estabelecimentos
                    .AsNoTracking()
                    .AnyAsync(e => e.Id == estabelecimentoId);

                if (!estExiste)
                {
                    throw new InvalidOperationException($"O estabelecimento com ID {estabelecimentoId} não foi encontrado.");
                }
            }

            foreach (var item in listaEntrada)
            {
                var atual = existentes.FirstOrDefault(h => h.DiaSemana == item.DiaSemana);

                if (atual == null)
                {
                    atual = new HorarioFuncionamento
                    {
                        EstabelecimentoId = estabelecimentoId,
                        DiaSemana = item.DiaSemana
                    };
                    _context.HorariosFuncionamento.Add(atual);
                    existentes.Add(atual);
                }

                atual.Ativo = item.Ativo;
                atual.HoraInicio = item.Ativo ? item.HoraInicio : null;
                atual.HoraFim = item.Ativo ? item.HoraFim : null;
            }

            await _context.SaveChangesAsync();

            return existentes
                .OrderBy(h => h.DiaSemana)
                .Select(h => new HorarioFuncionamentoDto
                {
                    Id = h.Id,
                    DiaSemana = h.DiaSemana,
                    Ativo = h.Ativo,
                    HoraInicio = h.HoraInicio,
                    HoraFim = h.HoraFim
                })
                .ToList();
        }

        private static string GerarSlugValido(string input)
        {
            var str = input.ToLowerInvariant();
            str = Regex.Replace(str, @"[^a-z0-9\s-]", "");
            str = Regex.Replace(str, @"\s+", "-").Trim('-');
            return str;
        }
    }
}