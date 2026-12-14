using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PapayAgenda.Infrastructure.Data;

#nullable disable

namespace PapayAgenda.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214183000_AddPagamentoSinal")]
public partial class AddPagamentoSinal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CobrancaExternaId",
            table: "Agendamentos",
            type: "longtext",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PagamentoExpiraEmUtc",
            table: "Agendamentos",
            type: "datetime(6)",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "StatusCobrancaPagamento",
            table: "Agendamentos",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "PercentualSinal",
            table: "Estabelecimentos",
            type: "decimal(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 50m);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CobrancaExternaId", table: "Agendamentos");
        migrationBuilder.DropColumn(name: "PagamentoExpiraEmUtc", table: "Agendamentos");
        migrationBuilder.DropColumn(name: "StatusCobrancaPagamento", table: "Agendamentos");
        migrationBuilder.DropColumn(name: "PercentualSinal", table: "Estabelecimentos");
    }
}
