using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class SharedCatalogCategories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "DraftPlatformCategoryId",
            table: "CatalogStyles",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "PublishedPlatformCategoryId",
            table: "CatalogStyles",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PlatformCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlatformCategories", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "PlatformCategories",
            columns: new[] { "Id", "Name", "Active", "SortOrder" },
            values: new object[,]
            {
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000001"), "Agbada", true, 10 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000002"), "Senator wear", true, 20 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000003"), "Kaftans", true, 30 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000004"), "Dresses", true, 40 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000005"), "Shirts", true, 50 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000006"), "Trousers", true, 60 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000007"), "Skirts", true, 70 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000008"), "Blouses", true, 80 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000009"), "Suits", true, 90 },
                { new Guid("5b931001-d0f1-42a1-bdcc-000000000010"), "Jumpsuits", true, 100 }
            });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_DraftPlatformCategoryId",
            table: "CatalogStyles",
            column: "DraftPlatformCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_CatalogStyles_PublishedPlatformCategoryId",
            table: "CatalogStyles",
            column: "PublishedPlatformCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_PlatformCategories_Name",
            table: "PlatformCategories",
            column: "Name",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_CatalogStyles_PlatformCategories_DraftPlatformCategoryId",
            table: "CatalogStyles",
            column: "DraftPlatformCategoryId",
            principalTable: "PlatformCategories",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CatalogStyles_PlatformCategories_PublishedPlatformCategoryId",
            table: "CatalogStyles",
            column: "PublishedPlatformCategoryId",
            principalTable: "PlatformCategories",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_CatalogStyles_PlatformCategories_DraftPlatformCategoryId",
            table: "CatalogStyles");

        migrationBuilder.DropForeignKey(
            name: "FK_CatalogStyles_PlatformCategories_PublishedPlatformCategoryId",
            table: "CatalogStyles");

        migrationBuilder.DropTable(
            name: "PlatformCategories");

        migrationBuilder.DropIndex(
            name: "IX_CatalogStyles_DraftPlatformCategoryId",
            table: "CatalogStyles");

        migrationBuilder.DropIndex(
            name: "IX_CatalogStyles_PublishedPlatformCategoryId",
            table: "CatalogStyles");

        migrationBuilder.DropColumn(
            name: "DraftPlatformCategoryId",
            table: "CatalogStyles");

        migrationBuilder.DropColumn(
            name: "PublishedPlatformCategoryId",
            table: "CatalogStyles");
    }
}
