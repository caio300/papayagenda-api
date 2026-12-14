using Microsoft.EntityFrameworkCore;
using PapayAgenda.Domain.Entities;

namespace PapayAgenda.Infrastructure.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Estabelecimento> Estabelecimentos { get; set; }
        public DbSet<Servico> Servicos { get; set; }
        public DbSet<Agendamento> Agendamentos { get; set; }
        public DbSet<BloqueioAgenda> BloqueiosAgenda { get; set; }
        public DbSet<FotoPortfolio> FotosPortfolio { get; set; }
        public DbSet<HorarioFuncionamento> HorariosFuncionamento { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Garante que o Slug do Estabelecimento seja único na base (ex: /inconstante)
            modelBuilder.Entity<Estabelecimento>()
                .HasIndex(e => e.Slug)
                .IsUnique();

            modelBuilder.Entity<Estabelecimento>()
                .Property(e => e.PercentualSinal)
                .HasPrecision(5, 2);

            modelBuilder.Entity<Estabelecimento>()
                .Property(e => e.MetaMensal)
                .HasPrecision(14, 2);

            // Relacionamento N para N entre Agendamento e Servico (Um agendamento pode ter múltiplos serviços)
            modelBuilder.Entity<Agendamento>()
                .HasMany(a => a.Servicos)
                .WithMany();

            modelBuilder.Entity<BloqueioAgenda>(entity =>
            {
                entity.Property(b => b.Motivo).HasMaxLength(200);
                entity.HasOne(b => b.Estabelecimento)
                    .WithMany()
                    .HasForeignKey(b => b.EstabelecimentoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<FotoPortfolio>(entity =>
            {
                entity.Property(f => f.UrlImagem)
                    .HasMaxLength(500)
                    .IsRequired();

                entity.HasOne(f => f.Estabelecimento)
                    .WithMany()
                    .HasForeignKey(f => f.EstabelecimentoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<HorarioFuncionamento>(entity =>
            {
                entity.HasIndex(h => new { h.EstabelecimentoId, h.DiaSemana })
                    .IsUnique();

                entity.Property(h => h.HoraInicio)
                    .HasColumnType("time(6)");

                entity.Property(h => h.HoraFim)
                    .HasColumnType("time(6)");

                entity.HasOne(h => h.Estabelecimento)
                    .WithMany(e => e.HorariosFuncionamento)
                    .HasForeignKey(h => h.EstabelecimentoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}