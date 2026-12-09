using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAlertValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "observed_value",
                table: "alerts",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "threshold",
                table: "alerts",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);
            // Alerts raised before these columns existed: take the numbers from their audit entry.
            migrationBuilder.Sql("""
                UPDATE alerts AS a
                SET observed_value = COALESCE((l.details_json ->> 'dailyKwh')::numeric, (l.details_json ->> 'eventCount')::numeric),
                    threshold = COALESCE((l.details_json ->> 'thresholdKwh')::numeric, (l.details_json ->> 'threshold')::numeric)
                FROM audit_logs AS l
                WHERE l.action_type = 'Create automatic alert'
                AND (l.details_json ->> 'alertId')::int = a.alert_id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "observed_value",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "threshold",
                table: "alerts");
        }
    }
}
