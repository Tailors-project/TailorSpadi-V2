using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class SubscriptionPlans : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "LogoBytes",
            table: "Tenants",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<DateTime>(
            name: "PlanEndsAtUtc",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PlanSnapshotJson",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PhotoBytes",
            table: "StaffEmployments",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<string>(
            name: "PhotoKey",
            table: "StaffEmployments",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PhotoBytes",
            table: "ShopOrders",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<DateTime>(
            name: "FirstQuotedAtUtc",
            table: "DesignRequests",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PhotoBytes",
            table: "DesignRequests",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<long>(
            name: "Bytes",
            table: "CatalogImages",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.Sql("""
            UPDATE "DesignRequests" SET "FirstQuotedAtUtc" = ("QuotesJson"::jsonb->0->>'SentAtUtc')::timestamptz
            WHERE "QuotesJson"::jsonb->0 IS NOT NULL;
            """);

        migrationBuilder.CreateTable(
            name: "PlanCatalogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                PlansJson = table.Column<string>(type: "text", nullable: false),
                TrialDays = table.Column<int>(type: "integer", nullable: false),
                TrialPlanId = table.Column<string>(type: "text", nullable: false),
                ActivatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanCatalogs", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlanCatalogs");

        migrationBuilder.DropColumn(
            name: "LogoBytes",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PlanEndsAtUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PlanSnapshotJson",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PhotoBytes",
            table: "StaffEmployments");

        migrationBuilder.DropColumn(
            name: "PhotoKey",
            table: "StaffEmployments");

        migrationBuilder.DropColumn(
            name: "PhotoBytes",
            table: "ShopOrders");

        migrationBuilder.DropColumn(
            name: "FirstQuotedAtUtc",
            table: "DesignRequests");

        migrationBuilder.DropColumn(
            name: "PhotoBytes",
            table: "DesignRequests");

        migrationBuilder.DropColumn(
            name: "Bytes",
            table: "CatalogImages");
    }
}
