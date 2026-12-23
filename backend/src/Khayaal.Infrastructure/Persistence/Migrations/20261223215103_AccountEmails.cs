using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Khayaal.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223215103_AccountEmails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "EmailIndex",
            table: "Users");

        migrationBuilder.AddColumn<string>(
            name: "PendingEmail",
            table: "Users",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "Users",
            column: "NormalizedEmail",
            unique: true,
            filter: "[IsDeleted] = 0 AND [NormalizedEmail] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "EmailIndex",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "PendingEmail",
            table: "Users");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "Users",
            column: "NormalizedEmail");
    }
}
