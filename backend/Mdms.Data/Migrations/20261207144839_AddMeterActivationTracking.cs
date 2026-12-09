using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMeterActivationTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<System.DateTimeOffset>(
                name: "activated_at",
                table: "meters",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                CREATE FUNCTION mdms_record_meter_activation() RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    IF NEW.status = 'Active' THEN
                        IF TG_OP = 'INSERT' THEN
                            NEW.activated_at := statement_timestamp();
                        ELSIF OLD.status IS DISTINCT FROM NEW.status THEN
                            NEW.activated_at := statement_timestamp();
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_meters_record_activation
                BEFORE INSERT OR UPDATE OF status ON meters
                FOR EACH ROW EXECUTE FUNCTION mdms_record_meter_activation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER trg_meters_record_activation ON meters;");
            migrationBuilder.Sql("DROP FUNCTION mdms_record_meter_activation();");

            migrationBuilder.DropColumn(name: "activated_at", table: "meters");
        }
    }
}
