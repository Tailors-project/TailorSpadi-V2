using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class BusinessControls : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "AcknowledgedBalance",
            table: "Tenants",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ClosureRequestedUtc",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "LaunchEligible",
            table: "Tenants",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "SuspensionCategory",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "SuspensionEndsUtc",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SuspensionReason",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SettingsJson",
            table: "PlanCatalogs",
            type: "text",
            nullable: false,
            defaultValue: "{}");

        // Only shops registered before deployment qualify. Activation is a separate admin action.
        migrationBuilder.Sql("""
            UPDATE "Tenants" SET "LaunchEligible" = TRUE WHERE "Status" IN ('Active', 'Suspended');
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_SuspensionEndsUtc",
            table: "Tenants",
            column: "SuspensionEndsUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Tenants_SuspensionEndsUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "AcknowledgedBalance",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "ClosureRequestedUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "LaunchEligible",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SuspensionCategory",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SuspensionEndsUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SuspensionReason",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SettingsJson",
            table: "PlanCatalogs");
    }
}
