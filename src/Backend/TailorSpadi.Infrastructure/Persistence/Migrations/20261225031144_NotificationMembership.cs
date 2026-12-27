using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class NotificationMembership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Notifications_CreatedAtUtc",
            table: "Notifications",
            column: "CreatedAtUtc",
            filter: "\"BroadcastAtUtc\" IS NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_Notifications_TenantMemberships_TenantId_RecipientId",
            table: "Notifications",
            columns: new[] { "TenantId", "RecipientId" },
            principalTable: "TenantMemberships",
            principalColumns: new[] { "TenantId", "UserId" },
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Notifications_TenantMemberships_TenantId_RecipientId",
            table: "Notifications");

        migrationBuilder.DropIndex(
            name: "IX_Notifications_CreatedAtUtc",
            table: "Notifications");
    }
}
