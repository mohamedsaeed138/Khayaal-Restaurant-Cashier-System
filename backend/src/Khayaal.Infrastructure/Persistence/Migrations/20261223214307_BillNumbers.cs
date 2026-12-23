using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Khayaal.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223214307_BillNumbers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Number",
            table: "Bills",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "NumberCounters",
            columns: table => new
            {
                Key = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                LastValue = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NumberCounters", x => x.Key);
            });

        // Receipts already printed show the ID, so those bills keep it as their number.
        migrationBuilder.Sql("UPDATE Bills SET Number = Id;");
        migrationBuilder.Sql("INSERT INTO NumberCounters ([Key], LastValue) SELECT 'Bill', ISNULL(MAX(Number), 0) FROM Bills;");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_Number",
            table: "Bills",
            column: "Number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "NumberCounters");

        migrationBuilder.DropIndex(
            name: "IX_Bills_Number",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "Number",
            table: "Bills");
    }
}
