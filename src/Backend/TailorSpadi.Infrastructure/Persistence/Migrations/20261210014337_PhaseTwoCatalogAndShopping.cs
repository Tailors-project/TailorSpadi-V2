using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class PhaseTwoCatalogAndShopping : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CatalogCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogCategories", x => x.Id);
                table.UniqueConstraint("AK_CatalogCategories_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_CatalogCategories_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomerAddresses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Label = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Line1 = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                State = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerAddresses", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerAddresses_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MeasurementProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Unit = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                ValuesJson = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MeasurementProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_MeasurementProfiles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ShoppingCarts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                GuestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Revision = table.Column<long>(type: "bigint", nullable: false),
                LinesJson = table.Column<string>(type: "jsonb", nullable: false),
                GuestConsumed = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShoppingCarts", x => x.Id);
                table.CheckConstraint("CK_ShoppingCarts_Owner", "(\"UserId\" IS NULL) <> (\"GuestHash\" IS NULL)");
                table.ForeignKey(
                    name: "FK_ShoppingCarts_TenantMemberships_TenantId_UserId",
                    columns: x => new { x.TenantId, x.UserId },
                    principalTable: "TenantMemberships",
                    principalColumns: new[] { "TenantId", "UserId" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShoppingCarts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WalkInCustomers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                Unit = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                MeasurementsJson = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WalkInCustomers", x => x.Id);
                table.ForeignKey(
                    name: "FK_WalkInCustomers_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CatalogStyles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                DraftJson = table.Column<string>(type: "text", nullable: false),
                DraftName = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                DraftCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                PublishedJson = table.Column<string>(type: "text", nullable: true),
                PublishedName = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: true),
                PublishedCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                PublishedPrice = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                Orderable = table.Column<bool>(type: "boolean", nullable: false),
                PublishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                FeaturedOrder = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogStyles", x => x.Id);
                table.UniqueConstraint("AK_CatalogStyles_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_CatalogStyles_CatalogCategories_TenantId_DraftCategoryId",
                    columns: x => new { x.TenantId, x.DraftCategoryId },
                    principalTable: "CatalogCategories",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CatalogStyles_CatalogCategories_TenantId_PublishedCategoryId",
                    columns: x => new { x.TenantId, x.PublishedCategoryId },
                    principalTable: "CatalogCategories",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CatalogStyles_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CatalogImages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                StyleId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogImages", x => x.Id);
                table.ForeignKey(
                    name: "FK_CatalogImages_CatalogStyles_TenantId_StyleId",
                    columns: x => new { x.TenantId, x.StyleId },
                    principalTable: "CatalogStyles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogCategories_TenantId_Name",
            table: "CatalogCategories",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CatalogImages_TenantId_StyleId",
            table: "CatalogImages",
            columns: new[] { "TenantId", "StyleId" });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_TenantId_DraftCategoryId",
            table: "CatalogStyles",
            columns: new[] { "TenantId", "DraftCategoryId" });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_TenantId_PublishedAtUtc",
            table: "CatalogStyles",
            columns: new[] { "TenantId", "PublishedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_TenantId_PublishedCategoryId",
            table: "CatalogStyles",
            columns: new[] { "TenantId", "PublishedCategoryId" });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_TenantId_Slug",
            table: "CatalogStyles",
            columns: new[] { "TenantId", "Slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CustomerAddresses_UserId",
            table: "CustomerAddresses",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_MeasurementProfiles_UserId",
            table: "MeasurementProfiles",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingCarts_TenantId_GuestHash",
            table: "ShoppingCarts",
            columns: new[] { "TenantId", "GuestHash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingCarts_TenantId_UserId",
            table: "ShoppingCarts",
            columns: new[] { "TenantId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WalkInCustomers_TenantId_Name",
            table: "WalkInCustomers",
            columns: new[] { "TenantId", "Name" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CatalogImages");

        migrationBuilder.DropTable(
            name: "CustomerAddresses");

        migrationBuilder.DropTable(
            name: "MeasurementProfiles");

        migrationBuilder.DropTable(
            name: "ShoppingCarts");

        migrationBuilder.DropTable(
            name: "WalkInCustomers");

        migrationBuilder.DropTable(
            name: "CatalogStyles");

        migrationBuilder.DropTable(
            name: "CatalogCategories");
    }
}
