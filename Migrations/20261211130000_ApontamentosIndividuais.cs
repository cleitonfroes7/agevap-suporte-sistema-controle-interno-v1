using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using versaoCsharp.Data;

namespace versaoCsharp.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261211130000_ApontamentosIndividuais")]
public sealed class ApontamentosIndividuais : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "apontamento_origem_id", table: "item", type: "int", nullable: true);
        migrationBuilder.CreateIndex(name: "ix_item_apontamento_origem", table: "item", column: "apontamento_origem_id");
        migrationBuilder.AddForeignKey(name: "fk_item_apontamento_origem", table: "item", column: "apontamento_origem_id",
            principalTable: "item", principalColumn: "id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "fk_item_apontamento_origem", table: "item");
        migrationBuilder.DropIndex(name: "ix_item_apontamento_origem", table: "item");
        migrationBuilder.DropColumn(name: "apontamento_origem_id", table: "item");
    }
}
