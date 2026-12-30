using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorSpadi.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class LearnerTraining : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "OfferExpiresAtUtc",
            table: "StaffEmployments",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TrainingJson",
            table: "StaffEmployments",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_StaffEmployments_OfferExpiresAtUtc",
            table: "StaffEmployments",
            column: "OfferExpiresAtUtc",
            filter: "\"OfferExpiresAtUtc\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_StaffEmployments_OfferExpiresAtUtc",
            table: "StaffEmployments");

        migrationBuilder.DropColumn(
            name: "OfferExpiresAtUtc",
            table: "StaffEmployments");

        migrationBuilder.DropColumn(
            name: "TrainingJson",
            table: "StaffEmployments");
    }
}
