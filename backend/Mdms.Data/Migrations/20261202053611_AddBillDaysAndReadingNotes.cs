using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBillDaysAndReadingNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "meter_readings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "meter_readings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "SmartMeter");

            migrationBuilder.CreateTable(
                name: "bill_days",
                columns: table => new
                {
                    bill_day_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    bill_id = table.Column<int>(type: "integer", nullable: false),
                    meter_id = table.Column<int>(type: "integer", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    reading_kwh = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    consumption_kwh = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    cost = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bill_days", x => x.bill_day_id);
                    table.CheckConstraint("ck_bill_days_values", "reading_kwh >= 0 AND consumption_kwh >= 0 AND cost >= 0");
                    table.ForeignKey(
                        name: "fk_bill_days_bills_bill_id",
                        column: x => x.bill_id,
                        principalTable: "bills",
                        principalColumn: "bill_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_bill_days_meters_meter_id",
                        column: x => x.meter_id,
                        principalTable: "meters",
                        principalColumn: "meter_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_meter_readings_source",
                table: "meter_readings",
                sql: "source IN ('SmartMeter', 'Manual', 'Estimated')");

            migrationBuilder.CreateIndex(
                name: "ix_bill_days_bill_id_meter_id_day",
                table: "bill_days",
                columns: new[] { "bill_id", "meter_id", "day" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bill_days_meter_id",
                table: "bill_days",
                column: "meter_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bill_days");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meter_readings_source",
                table: "meter_readings");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "meter_readings");

            migrationBuilder.DropColumn(
                name: "source",
                table: "meter_readings");
        }
    }
}
