using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using versaoCsharp.Data;

namespace versaoCsharp.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261211120000_AddNumeroSiga")]
public sealed class AddNumeroSiga : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "numero_siga", table: "processo",
            type: "varchar(200)", maxLength: 200, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "numero_siga", table: "processo");
    }
}
