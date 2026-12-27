using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ManualPayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "DefaultDepositPercent",
            table: "Tenants",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PaymentSettingsVersion",
            table: "Tenants",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<bool>(
            name: "PaymentTrackingDisabled",
            table: "Tenants",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "PaymentsJson",
            table: "ShopOrders",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DefaultDepositPercent",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PaymentSettingsVersion",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PaymentTrackingDisabled",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "PaymentsJson",
            table: "ShopOrders");
    }
}
