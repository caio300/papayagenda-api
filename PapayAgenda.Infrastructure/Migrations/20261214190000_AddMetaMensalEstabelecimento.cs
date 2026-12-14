using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PapayAgenda.Infrastructure.Data;

#nullable disable

namespace PapayAgenda.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214190000_AddMetaMensalEstabelecimento")]
public partial class AddMetaMensalEstabelecimento : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "MetaMensal",
            table: "Estabelecimentos",
            type: "decimal(14,2)",
            precision: 14,
            scale: 2,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MetaMensal",
            table: "Estabelecimentos");
    }
}
