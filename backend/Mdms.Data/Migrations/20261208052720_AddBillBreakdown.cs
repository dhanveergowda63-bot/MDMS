using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBillBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "energy_charge",
                table: "bills",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "fixed_charge",
                table: "bills",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "late_fee",
                table: "bills",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reminder_sent_at",
                table: "bills",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "tax_amount",
                table: "bills",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_bills_breakdown",
                table: "bills",
                sql: "(energy_charge IS NULL AND fixed_charge IS NULL AND tax_amount IS NULL) OR (energy_charge >= 0 AND fixed_charge >= 0 AND tax_amount >= 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bills_late_fee",
                table: "bills",
                sql: "late_fee >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_bills_breakdown",
                table: "bills");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bills_late_fee",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "energy_charge",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "fixed_charge",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "late_fee",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "reminder_sent_at",
                table: "bills");

            migrationBuilder.DropColumn(
                name: "tax_amount",
                table: "bills");
        }
    }
}
