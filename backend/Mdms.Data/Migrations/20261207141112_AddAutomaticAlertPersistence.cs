using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomaticAlertPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "status_change_note",
                table: "alerts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "status_changed_at",
                table: "alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "status_changed_by",
                table: "alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_alerts_status_changed_by",
                table: "alerts",
                column: "status_changed_by");

            migrationBuilder.CreateIndex(
                name: "ux_alerts_meter_type_unresolved",
                table: "alerts",
                columns: new[] { "meter_id", "type" },
                unique: true,
                filter: "status <> 'Resolved' AND type IN ('High consumption', 'Low consumption', 'Abnormal reading', 'Inactive meter')");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts",
                column: "status_changed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_alerts_users_status_changed_by",
                table: "alerts");

            migrationBuilder.DropIndex(
                name: "ix_alerts_status_changed_by",
                table: "alerts");

            migrationBuilder.DropIndex(
                name: "ux_alerts_meter_type_unresolved",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "status_change_note",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "status_changed_at",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "status_changed_by",
                table: "alerts");
        }
    }
}
