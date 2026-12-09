using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBulkCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bulk_command_requests",
                columns: table => new
                {
                    bulk_command_request_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    requested_by = table.Column<int>(type: "integer", nullable: false),
                    zone_id = table.Column<int>(type: "integer", nullable: true),
                    command_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bulk_command_requests", x => x.bulk_command_request_id);
                    table.CheckConstraint("ck_bulk_command_requests_type", "command_type IN ('Ping', 'LatestReading')");
                    table.ForeignKey(
                        name: "fk_bulk_command_requests_users_requested_by",
                        column: x => x.requested_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bulk_command_requests_zones_zone_id",
                        column: x => x.zone_id,
                        principalTable: "zones",
                        principalColumn: "zone_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "meter_commands",
                columns: table => new
                {
                    meter_command_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    bulk_command_request_id = table.Column<int>(type: "integer", nullable: false),
                    meter_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    result = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meter_commands", x => x.meter_command_id);
                    table.CheckConstraint("ck_meter_commands_attempts", "attempts >= 0");
                    table.CheckConstraint("ck_meter_commands_status", "status IN ('Pending', 'Queued', 'Processing', 'Succeeded', 'Failed')");
                    table.ForeignKey(
                        name: "fk_meter_commands_bulk_command_requests_bulk_command_request_id",
                        column: x => x.bulk_command_request_id,
                        principalTable: "bulk_command_requests",
                        principalColumn: "bulk_command_request_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_meter_commands_meters_meter_id",
                        column: x => x.meter_id,
                        principalTable: "meters",
                        principalColumn: "meter_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bulk_command_requests_created_at",
                table: "bulk_command_requests",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_bulk_command_requests_requested_by",
                table: "bulk_command_requests",
                column: "requested_by");

            migrationBuilder.CreateIndex(
                name: "ix_bulk_command_requests_zone_id",
                table: "bulk_command_requests",
                column: "zone_id");

            migrationBuilder.CreateIndex(
                name: "ix_meter_commands_bulk_command_request_id_meter_id",
                table: "meter_commands",
                columns: new[] { "bulk_command_request_id", "meter_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_meter_commands_meter_id",
                table: "meter_commands",
                column: "meter_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "meter_commands");

            migrationBuilder.DropTable(
                name: "bulk_command_requests");
        }
    }
}
