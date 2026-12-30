using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class SupportRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SupportGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                AdministratorId = table.Column<Guid>(type: "uuid", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                Areas = table.Column<string[]>(type: "text[]", nullable: false),
                RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ClosedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Revision = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportGrants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SupportTickets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Contact = table.Column<string>(type: "text", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                Business = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Conversation = table.Column<string>(type: "text", nullable: false),
                Screenshots = table.Column<byte[][]>(type: "bytea[]", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                TokenHash = table.Column<string>(type: "text", nullable: true),
                TokenExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                AwaitingSupport = table.Column<bool>(type: "boolean", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportTickets", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SupportGrants_AdministratorId_TenantId",
            table: "SupportGrants",
            columns: new[] { "AdministratorId", "TenantId" });

        migrationBuilder.CreateIndex(
            name: "IX_SupportTickets_Reference",
            table: "SupportTickets",
            column: "Reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SupportTickets_TenantId_UpdatedAtUtc",
            table: "SupportTickets",
            columns: new[] { "TenantId", "UpdatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_SupportTickets_TokenHash",
            table: "SupportTickets",
            column: "TokenHash");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SupportGrants");

        migrationBuilder.DropTable(
            name: "SupportTickets");
    }
}
