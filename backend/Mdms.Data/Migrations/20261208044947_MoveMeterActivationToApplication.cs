using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mdms.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoveMeterActivationToApplication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AddMeterActivationTracking already created the column outside the EF model.
            migrationBuilder.Sql("""
                DROP TRIGGER trg_meters_record_activation ON meters;
                DROP FUNCTION mdms_record_meter_activation();

                UPDATE meters AS m
                SET activated_at = CURRENT_TIMESTAMP
                WHERE m.status = 'Active' AND m.activated_at IS NULL
                  AND NOT EXISTS (SELECT 1 FROM meter_readings AS r WHERE r.meter_id = m.meter_id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Preserve the monitoring timestamps when restoring the old trigger.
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
    }
}
