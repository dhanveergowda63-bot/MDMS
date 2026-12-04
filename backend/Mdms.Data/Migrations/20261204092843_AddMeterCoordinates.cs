using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMeterCoordinates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "latitude",
                table: "meters",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "longitude",
                table: "meters",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_meters_coordinates",
                table: "meters",
                sql: "(latitude IS NULL) = (longitude IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meters_latitude",
                table: "meters",
                sql: "latitude BETWEEN -90 AND 90");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meters_longitude",
                table: "meters",
                sql: "longitude BETWEEN -180 AND 180");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_meters_coordinates",
                table: "meters");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meters_latitude",
                table: "meters");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meters_longitude",
                table: "meters");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "meters");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "meters");
        }
    }
}
