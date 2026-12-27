using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class OrderNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "OrderEmailsDisabled",
            table: "TenantMemberships",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "Notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                Management = table.Column<bool>(type: "boolean", nullable: false),
                EventKey = table.Column<string>(type: "text", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                Path = table.Column<string>(type: "text", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReadAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                BroadcastAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                NextAttemptUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                EmailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_NextAttemptUtc",
            table: "Notifications",
            column: "NextAttemptUtc",
            filter: "\"NextAttemptUtc\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_TenantId_RecipientId_CreatedAtUtc",
            table: "Notifications",
            columns: new[] { "TenantId", "RecipientId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_TenantId_RecipientId_EventKey",
            table: "Notifications",
            columns: new[] { "TenantId", "RecipientId", "EventKey" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Notifications");

        migrationBuilder.DropColumn(
            name: "OrderEmailsDisabled",
            table: "TenantMemberships");
    }
}
