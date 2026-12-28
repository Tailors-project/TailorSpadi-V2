using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class StaffInvitationsAndEmployment : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "LastStaffNumber",
            table: "Tenants",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "StaffPrefix",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "StaffSessionId",
            table: "TenantMemberships",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "WasCustomer",
            table: "TenantMemberships",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "StaffEmployments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                StaffId = table.Column<string>(type: "text", nullable: false),
                Roles = table.Column<string[]>(type: "text[]", nullable: false),
                EmploymentType = table.Column<string>(type: "text", nullable: false),
                Skills = table.Column<string>(type: "text", nullable: false),
                WorkPhone = table.Column<string>(type: "text", nullable: false),
                EmergencyContact = table.Column<string>(type: "text", nullable: false),
                InternalNotes = table.Column<string>(type: "text", nullable: false),
                JoinedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ExitReason = table.Column<string>(type: "text", nullable: true),
                Revision = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffEmployments", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffEmployments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StaffEmployments_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StaffInvitations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                NormalizedEmail = table.Column<string>(type: "text", nullable: false),
                Roles = table.Column<string[]>(type: "text[]", nullable: false),
                EmploymentType = table.Column<string>(type: "text", nullable: false),
                Skills = table.Column<string>(type: "text", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                SentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                AcceptedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LinkId = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<string>(type: "text", nullable: true),
                CodeExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StaffInvitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_StaffInvitations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StaffEmployments_TenantId_StaffId",
            table: "StaffEmployments",
            columns: new[] { "TenantId", "StaffId" },
            unique: true,
            filter: "\"EndedAtUtc\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_StaffEmployments_UserId",
            table: "StaffEmployments",
            column: "UserId",
            unique: true,
            filter: "\"EndedAtUtc\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_StaffInvitations_LinkId",
            table: "StaffInvitations",
            column: "LinkId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StaffInvitations_NormalizedEmail_Status",
            table: "StaffInvitations",
            columns: new[] { "NormalizedEmail", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_StaffInvitations_TenantId_NormalizedEmail",
            table: "StaffInvitations",
            columns: new[] { "TenantId", "NormalizedEmail" },
            unique: true,
            filter: "\"Status\" = 'Pending'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StaffEmployments");

        migrationBuilder.DropTable(
            name: "StaffInvitations");

        migrationBuilder.DropColumn(
            name: "LastStaffNumber",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "StaffPrefix",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "StaffSessionId",
            table: "TenantMemberships");

        migrationBuilder.DropColumn(
            name: "WasCustomer",
            table: "TenantMemberships");
    }
}
