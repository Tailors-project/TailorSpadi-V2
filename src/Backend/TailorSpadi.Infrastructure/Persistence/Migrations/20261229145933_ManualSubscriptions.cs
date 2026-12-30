using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ManualSubscriptions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "SubscriptionDueUtc",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SubscriptionJson",
            table: "Tenants",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AccountsJson",
            table: "PlanCatalogs",
            type: "text",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.CreateTable(
            name: "SubscriptionPayments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "text", nullable: false),
                BankJson = table.Column<string>(type: "text", nullable: false),
                TermsJson = table.Column<string>(type: "text", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Months = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric", nullable: false),
                Price = table.Column<decimal>(type: "numeric", nullable: false),
                PreviousPeriod = table.Column<Guid>(type: "uuid", nullable: true),
                SubmittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Proof = table.Column<byte[]>(type: "bytea", nullable: true),
                ProofType = table.Column<string>(type: "text", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                Rejection = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SubscriptionPayments", x => x.Id);
                table.ForeignKey(
                    name: "FK_SubscriptionPayments_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_SubscriptionDueUtc",
            table: "Tenants",
            column: "SubscriptionDueUtc");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionPayments_Reference",
            table: "SubscriptionPayments",
            column: "Reference",
            unique: true,
            filter: "\"Rejection\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_SubscriptionPayments_TenantId_SubmittedAtUtc",
            table: "SubscriptionPayments",
            columns: new[] { "TenantId", "SubmittedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SubscriptionPayments");

        migrationBuilder.DropIndex(
            name: "IX_Tenants_SubscriptionDueUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SubscriptionDueUtc",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "SubscriptionJson",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "AccountsJson",
            table: "PlanCatalogs");
    }
}
