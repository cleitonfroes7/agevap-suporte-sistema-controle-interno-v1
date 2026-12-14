using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using versaoCsharp.Data;

namespace versaoCsharp.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214160000_AddSgqIdentity")]
public sealed class AddSgqIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("sgq_user_id", "usuario", type: "varchar(128)", maxLength: 128, nullable: true, collation: "utf8mb4_bin")
            .Annotation("MySql:CharSet", "utf8mb4");
        migrationBuilder.CreateIndex("ix_usuario_sgq_user_id", "usuario", "sgq_user_id", unique: true);
        migrationBuilder.AlterColumn<string>("email", "usuario", type: "varchar(254)", maxLength: 254, nullable: false,
            oldClrType: typeof(string), oldType: "varchar(100)", oldMaxLength: 100).Annotation("MySql:CharSet", "utf8mb4");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Reversão automática bloqueada para preservar vínculos SGQ e e-mails existentes.");
}
