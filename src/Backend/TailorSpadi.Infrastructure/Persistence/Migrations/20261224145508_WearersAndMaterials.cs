using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;
/// <inheritdoc />
public partial class WearersAndMaterials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            table: "WalkInCustomers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HistoryJson",
            table: "WalkInCustomers",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "WearersJson",
            table: "WalkInCustomers",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "MeasurementSettingsJson",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PreparationJson",
            table: "ShopOrders",
            type: "text",
            nullable: false,
            defaultValue: "{}");

        migrationBuilder.AddColumn<int>(
            name: "PreparationVersion",
            table: "ShopOrders",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            table: "MeasurementProfiles",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HistoryJson",
            table: "MeasurementProfiles",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "Wearer",
            table: "MeasurementProfiles",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            table: "WalkInCustomers");

        migrationBuilder.DropColumn(
            name: "HistoryJson",
            table: "WalkInCustomers");

        migrationBuilder.DropColumn(
            name: "WearersJson",
            table: "WalkInCustomers");

        migrationBuilder.DropColumn(
            name: "MeasurementSettingsJson",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PreparationJson",
            table: "ShopOrders");

        migrationBuilder.DropColumn(
            name: "PreparationVersion",
            table: "ShopOrders");

        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            table: "MeasurementProfiles");

        migrationBuilder.DropColumn(
            name: "HistoryJson",
            table: "MeasurementProfiles");

        migrationBuilder.DropColumn(
            name: "Wearer",
            table: "MeasurementProfiles");
    }
}
