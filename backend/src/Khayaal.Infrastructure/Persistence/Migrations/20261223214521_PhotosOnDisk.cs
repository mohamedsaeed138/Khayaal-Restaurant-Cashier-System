using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Khayaal.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223214521_PhotosOnDisk : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Photos are files from here on. Refuse to throw away any that are still in the database.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM MenuItems WHERE ImageId IS NOT NULL) THROW 51000, 'Menu items still have photos inside the database. Remove them, upgrade, then upload them again.', 1;");

        migrationBuilder.DropForeignKey(
            name: "FK_MenuItems_Images_ImageId",
            table: "MenuItems");

        migrationBuilder.DropTable(
            name: "Images");

        migrationBuilder.DropIndex(
            name: "IX_MenuItems_ImageId",
            table: "MenuItems");

        migrationBuilder.DropColumn(
            name: "ImageId",
            table: "MenuItems");

        migrationBuilder.AddColumn<string>(
            name: "PhotoName",
            table: "MenuItems",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PhotoName",
            table: "MenuItems");

        migrationBuilder.AddColumn<int>(
            name: "ImageId",
            table: "MenuItems",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Images",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Images", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_ImageId",
            table: "MenuItems",
            column: "ImageId");

        migrationBuilder.AddForeignKey(
            name: "FK_MenuItems_Images_ImageId",
            table: "MenuItems",
            column: "ImageId",
            principalTable: "Images",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }
}
