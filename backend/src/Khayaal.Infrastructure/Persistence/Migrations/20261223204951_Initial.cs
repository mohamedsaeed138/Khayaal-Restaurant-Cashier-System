using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Khayaal.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223204951_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ApprovalGrants",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Target = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ApproverId = table.Column<int>(type: "int", nullable: false),
                RequesterId = table.Column<int>(type: "int", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                UsedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalGrants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: true),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ApprovedById = table.Column<int>(type: "int", nullable: true),
                Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                EntityId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Bills",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CashierName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Total = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                PaymentMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                CashReceived = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                StockOverrideById = table.Column<int>(type: "int", nullable: true),
                IsVoided = table.Column<bool>(type: "bit", nullable: false),
                VoidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                VoidedById = table.Column<int>(type: "int", nullable: true),
                VoidApprovedById = table.Column<int>(type: "int", nullable: true),
                VoidReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                WasPrepared = table.Column<bool>(type: "bit", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bills", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Images",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Images", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RawMaterials",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                LowStockThreshold = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RawMaterials", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Tables",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Number = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tables", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FullName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                Language = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                AccessFailedCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogDetails",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AuditLogId = table.Column<long>(type: "bigint", nullable: false),
                Field = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OldValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                NewValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogDetails", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditLogDetails_AuditLogs_AuditLogId",
                    column: x => x.AuditLogId,
                    principalTable: "AuditLogs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MenuItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Price = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                ImageId = table.Column<int>(type: "int", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_MenuItems_Images_ImageId",
                    column: x => x.ImageId,
                    principalTable: "Images",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BillIngredient",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BillId = table.Column<int>(type: "int", nullable: false),
                RawMaterialId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillIngredient", x => x.Id);
                table.ForeignKey(
                    name: "FK_BillIngredient_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillIngredient_RawMaterials_RawMaterialId",
                    column: x => x.RawMaterialId,
                    principalTable: "RawMaterials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Purchases",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RawMaterialId = table.Column<int>(type: "int", nullable: false),
                MaterialName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                MaterialCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Total = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                BuyerName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsReversed = table.Column<bool>(type: "bit", nullable: false),
                ReversedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReversedById = table.Column<int>(type: "int", nullable: true),
                ReversalReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Purchases", x => x.Id);
                table.ForeignKey(
                    name: "FK_Purchases_RawMaterials_RawMaterialId",
                    column: x => x.RawMaterialId,
                    principalTable: "RawMaterials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Bookings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TableId = table.Column<int>(type: "int", nullable: false),
                CustomerName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bookings", x => x.Id);
                table.ForeignKey(
                    name: "FK_Bookings_Tables_TableId",
                    column: x => x.TableId,
                    principalTable: "Tables",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<int>(type: "int", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserClaims_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_UserLogins_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserTokens",
            columns: table => new
            {
                UserId = table.Column<int>(type: "int", nullable: false),
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_UserTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BillLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BillId = table.Column<int>(type: "int", nullable: false),
                MenuItemId = table.Column<int>(type: "int", nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                LineTotal = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_BillLines_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillLines_MenuItems_MenuItemId",
                    column: x => x.MenuItemId,
                    principalTable: "MenuItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RecipeLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                MenuItemId = table.Column<int>(type: "int", nullable: false),
                RawMaterialId = table.Column<int>(type: "int", nullable: false),
                QuantityNeeded = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecipeLines_MenuItems_MenuItemId",
                    column: x => x.MenuItemId,
                    principalTable: "MenuItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RecipeLines_RawMaterials_RawMaterialId",
                    column: x => x.RawMaterialId,
                    principalTable: "RawMaterials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockMovements",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RawMaterialId = table.Column<int>(type: "int", nullable: false),
                Change = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                BalanceAfter = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                BillId = table.Column<int>(type: "int", nullable: true),
                PurchaseId = table.Column<int>(type: "int", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedById = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastUpdatedById = table.Column<int>(type: "int", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedById = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockMovements_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_Purchases_PurchaseId",
                    column: x => x.PurchaseId,
                    principalTable: "Purchases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_RawMaterials_RawMaterialId",
                    column: x => x.RawMaterialId,
                    principalTable: "RawMaterials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalGrants_TokenHash",
            table: "ApprovalGrants",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogDetails_AuditLogId",
            table: "AuditLogDetails",
            column: "AuditLogId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_AtUtc",
            table: "AuditLogs",
            column: "AtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_EntityType_EntityId_AtUtc",
            table: "AuditLogs",
            columns: new[] { "EntityType", "EntityId", "AtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_TraceId",
            table: "AuditLogs",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId_AtUtc",
            table: "AuditLogs",
            columns: new[] { "UserId", "AtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_BillIngredient_BillId",
            table: "BillIngredient",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_BillIngredient_RawMaterialId",
            table: "BillIngredient",
            column: "RawMaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_BillId",
            table: "BillLines",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_MenuItemId",
            table: "BillLines",
            column: "MenuItemId");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_CreatedAtUtc",
            table: "Bills",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_CreatedById_CreatedAtUtc",
            table: "Bills",
            columns: new[] { "CreatedById", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Bills_IdempotencyKey",
            table: "Bills",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_StartUtc",
            table: "Bookings",
            column: "StartUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_TableId_StartUtc",
            table: "Bookings",
            columns: new[] { "TableId", "StartUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_Category",
            table: "MenuItems",
            column: "Category");

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_ImageId",
            table: "MenuItems",
            column: "ImageId");

        migrationBuilder.CreateIndex(
            name: "IX_MenuItems_Name",
            table: "MenuItems",
            column: "Name",
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_CreatedAtUtc",
            table: "Purchases",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_RawMaterialId",
            table: "Purchases",
            column: "RawMaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_RawMaterials_Name",
            table: "RawMaterials",
            column: "Name",
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_RecipeLines_MenuItemId_RawMaterialId",
            table: "RecipeLines",
            columns: new[] { "MenuItemId", "RawMaterialId" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_RecipeLines_RawMaterialId",
            table: "RecipeLines",
            column: "RawMaterialId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_BillId",
            table: "StockMovements",
            column: "BillId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_CreatedAtUtc",
            table: "StockMovements",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_PurchaseId",
            table: "StockMovements",
            column: "PurchaseId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_RawMaterialId_CreatedAtUtc",
            table: "StockMovements",
            columns: new[] { "RawMaterialId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Tables_Number",
            table: "Tables",
            column: "Number",
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_UserId",
            table: "UserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserLogins_UserId",
            table: "UserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "Users",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "Users",
            column: "NormalizedUserName",
            unique: true,
            filter: "[IsDeleted] = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ApprovalGrants");

        migrationBuilder.DropTable(
            name: "AuditLogDetails");

        migrationBuilder.DropTable(
            name: "BillIngredient");

        migrationBuilder.DropTable(
            name: "BillLines");

        migrationBuilder.DropTable(
            name: "Bookings");

        migrationBuilder.DropTable(
            name: "RecipeLines");

        migrationBuilder.DropTable(
            name: "Settings");

        migrationBuilder.DropTable(
            name: "StockMovements");

        migrationBuilder.DropTable(
            name: "UserClaims");

        migrationBuilder.DropTable(
            name: "UserLogins");

        migrationBuilder.DropTable(
            name: "UserTokens");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "Tables");

        migrationBuilder.DropTable(
            name: "MenuItems");

        migrationBuilder.DropTable(
            name: "Bills");

        migrationBuilder.DropTable(
            name: "Purchases");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropTable(
            name: "Images");

        migrationBuilder.DropTable(
            name: "RawMaterials");
    }
}
