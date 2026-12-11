using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class PlatformStyleGallery : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GalleryStyles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Alt = table.Column<string>(type: "text", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                StarterFile = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GalleryStyles", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "GalleryStyles",
            columns: new[] { "Id", "Name", "Alt", "Position", "StarterFile" },
            values: new object[,]
            {
                { new Guid("f41dda37-c7b1-4ae5-aa2d-4425cad4fe0e"), "Forest agbada", "Full-length forest green agbada with gold embroidery and a matching fila.", 10, "forest-agbada.webp" },
                { new Guid("f049d15f-b676-42f3-91cc-b37006e1698a"), "Copper aso oke", "Copper and gold woven wrapper with a matching blouse and gele.", 20, "copper-aso-oke.webp" },
                { new Guid("5e0cb6af-bb7e-4aa4-9cc4-8221f137c8a1"), "Ivory senator", "Ivory senator tunic with matching tailored trousers.", 30, "ivory-senator.webp" }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GalleryStyles");
    }
}
