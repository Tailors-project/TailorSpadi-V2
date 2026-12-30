using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class BusinessAccessAndAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "NewValue",
            table: "AuditLog",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PreviousValue",
            table: "AuditLog",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RecordId",
            table: "AuditLog",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "OneBusinessPerWorker",
            table: "TenantMemberships",
            column: "UserId",
            unique: true,
            filter: "\"Role\" IN ('TenantOwner', 'TenantManager', 'TenantStaff')");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLog_TenantId_CreatedAtUtc_Id",
            table: "AuditLog",
            columns: new[] { "TenantId", "CreatedAtUtc", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "OneBusinessPerWorker",
            table: "TenantMemberships");

        migrationBuilder.DropIndex(
            name: "IX_AuditLog_TenantId_CreatedAtUtc_Id",
            table: "AuditLog");

        migrationBuilder.DropColumn(
            name: "NewValue",
            table: "AuditLog");

        migrationBuilder.DropColumn(
            name: "PreviousValue",
            table: "AuditLog");

        migrationBuilder.DropColumn(
            name: "RecordId",
            table: "AuditLog");
    }
}
