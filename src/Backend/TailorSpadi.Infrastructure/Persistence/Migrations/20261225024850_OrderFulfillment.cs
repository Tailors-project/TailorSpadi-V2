using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderFulfillment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FulfillmentSettingsVersion",
                table: "Tenants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "OffersDelivery",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PickupDisabled",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryFee",
                table: "ShopOrders",
                type: "numeric(20,2)",
                precision: 20,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FulfillmentEvent",
                table: "ShopOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FulfillmentVersion",
                table: "ShopOrders",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FulfillmentSettingsVersion",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "OffersDelivery",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PickupDisabled",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "DeliveryFee",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "FulfillmentEvent",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "FulfillmentVersion",
                table: "ShopOrders");
        }
    }
}
