using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class MakeAlertOccurrencesDurable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts");

            migrationBuilder.CreateTable(
                name: "automatic_alert_occurrences",
                columns: table => new
                {
                    meter_id = table.Column<int>(type: "integer", nullable: false),
                    alert_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    occurrence_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_automatic_alert_occurrences", x => new { x.meter_id, x.alert_type, x.occurrence_key });
                    table.CheckConstraint("ck_automatic_alert_occurrences_type", "alert_type IN ('High consumption', 'Low consumption', 'Abnormal reading', 'Inactive meter')");
                    table.ForeignKey(
                        name: "fk_automatic_alert_occurrences_meters_meter_id",
                        column: x => x.meter_id,
                        principalTable: "meters",
                        principalColumn: "meter_id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Carry forward successful structured occurrences before audit retention can remove them.
            migrationBuilder.Sql("""
                INSERT INTO automatic_alert_occurrences (meter_id, alert_type, occurrence_key, created_at)
                SELECT m.meter_id, rule.alert_type, l.resource_id, MIN(l.logged_at)
                FROM audit_logs AS l
                JOIN (VALUES
                    ('HighConsumptionOccurrence', 'High consumption'),
                    ('LowConsumptionOccurrence', 'Low consumption'),
                    ('AbnormalReadingOccurrence', 'Abnormal reading'),
                    ('InactiveMeterOccurrence', 'Inactive meter')
                ) AS rule(resource_type, alert_type) ON l.resource_type = rule.resource_type
                JOIN meters AS m ON m.meter_id = CASE
                    WHEN split_part(l.resource_id, ':', 1) ~ '^[1-9][0-9]{0,9}$'
                    THEN split_part(l.resource_id, ':', 1)::bigint
                END
                WHERE l.action_type = 'Create automatic alert' AND l.status = 'Success'
                  AND length(l.resource_id) <= 80 AND (
                      (rule.alert_type = 'Inactive meter' AND l.resource_id ~ '^[0-9]+:(reading|activation):[0-9]+$')
                      OR (rule.alert_type <> 'Inactive meter' AND l.resource_id ~ '^[0-9]+:[0-9]{4}-[0-9]{2}-[0-9]{2}$')
                  )
                GROUP BY m.meter_id, rule.alert_type, l.resource_id
                ON CONFLICT (meter_id, alert_type, occurrence_key) DO NOTHING;
                """);

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts",
                column: "status_changed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts");

            migrationBuilder.DropTable(
                name: "automatic_alert_occurrences");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts",
                column: "status_changed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
