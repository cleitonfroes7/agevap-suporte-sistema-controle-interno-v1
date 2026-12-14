using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using versaoCsharp.Data;

namespace versaoCsharp.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214140000_ChecklistEntidadeENup")]
public sealed class ChecklistEntidadeENup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("entidade", "processo", type: "varchar(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>("entidade", "checklist", type: "varchar(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>("modelo_versao", "checklist", type: "varchar(80)", maxLength: 80, nullable: true);
        migrationBuilder.AddColumn<string>("nup", "item", type: "varchar(1000)", maxLength: 1000, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("Reversão automática desativada para preservar entidade, versão e NUPs registrados.");
    }
}
