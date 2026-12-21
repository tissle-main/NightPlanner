using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DomainModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "instruments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    site_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    capabilities = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instruments", x => x.id);
                    table.ForeignKey(
                        name: "fk_instruments_sites_site_id",
                        column: x => x.site_id,
                        principalTable: "sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "nights",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    site_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nights", x => x.id);
                    table.CheckConstraint("ck_nights_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_nights_sites_site_id",
                        column: x => x.site_id,
                        principalTable: "sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "programs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    category = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    principal_investigator_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    allocated_minutes = table.Column<int>(type: "integer", nullable: false),
                    used_minutes = table.Column<int>(type: "integer", nullable: false),
                    reserved_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programs", x => x.id);
                    table.CheckConstraint("ck_programs_minutes", "allocated_minutes >= 0 AND used_minutes >= 0 AND reserved_minutes >= 0");
                    table.CheckConstraint("ck_programs_quota", "used_minutes + reserved_minutes <= allocated_minutes");
                });

            migrationBuilder.CreateTable(
                name: "targets",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    right_ascension_deg = table.Column<double>(type: "double precision", nullable: false),
                    declination_deg = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_targets", x => x.id);
                    table.CheckConstraint("ck_targets_declination", "declination_deg BETWEEN -90 AND 90");
                    table.CheckConstraint("ck_targets_right_ascension", "right_ascension_deg >= 0 AND right_ascension_deg < 360");
                });

            migrationBuilder.CreateTable(
                name: "telescopes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    site_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    change_over_minutes = table.Column<int>(type: "integer", nullable: false),
                    slew_rate_deg_per_min = table.Column<double>(type: "double precision", nullable: false),
                    settle_minutes = table.Column<int>(type: "integer", nullable: false),
                    ports = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_telescopes", x => x.id);
                    table.CheckConstraint("ck_telescopes_change_over", "change_over_minutes >= 0");
                    table.CheckConstraint("ck_telescopes_ports", "ports BETWEEN 1 AND 3");
                    table.CheckConstraint("ck_telescopes_settle", "settle_minutes >= 0");
                    table.CheckConstraint("ck_telescopes_slew_rate", "slew_rate_deg_per_min > 0");
                    table.ForeignKey(
                        name: "fk_telescopes_sites_site_id",
                        column: x => x.site_id,
                        principalTable: "sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weather_forecast_hours",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    site_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cloud_cover = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    seeing = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    humidity = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    wind_speed = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weather_forecast_hours", x => x.id);
                    table.CheckConstraint("ck_weather_forecast_hours_cloud_cover", "cloud_cover BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_weather_forecast_hours_humidity", "humidity BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_weather_forecast_hours_seeing", "seeing > 0");
                    table.CheckConstraint("ck_weather_forecast_hours_wind_speed", "wind_speed >= 0");
                    table.ForeignKey(
                        name: "fk_weather_forecast_hours_sites_site_id",
                        column: x => x.site_id,
                        principalTable: "sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "night_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    night_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_night_plans", x => x.id);
                    table.ForeignKey(
                        name: "fk_night_plans_nights_night_id",
                        column: x => x.night_id,
                        principalTable: "nights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "observation_blocks",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    program_id = table.Column<int>(type: "integer", nullable: false),
                    target_id = table.Column<int>(type: "integer", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    required_capabilities = table.Column<string[]>(type: "text[]", nullable: false),
                    max_cloud_cover = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    max_seeing = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    earliest_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    latest_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    failed_attempts = table.Column<int>(type: "integer", nullable: false),
                    last_return_reason = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_observation_blocks", x => x.id);
                    table.CheckConstraint("ck_observation_blocks_duration", "duration_minutes BETWEEN 5 AND 480");
                    table.CheckConstraint("ck_observation_blocks_failed_attempts", "failed_attempts BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_observation_blocks_max_cloud_cover", "max_cloud_cover BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_observation_blocks_max_seeing", "max_seeing > 0");
                    table.CheckConstraint("ck_observation_blocks_start_window", "(earliest_start IS NULL) = (latest_start IS NULL) AND earliest_start <= latest_start");
                    table.ForeignKey(
                        name: "fk_observation_blocks_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_observation_blocks_targets_target_id",
                        column: x => x.target_id,
                        principalTable: "targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visibility_windows",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    target_id = table.Column<int>(type: "integer", nullable: false),
                    night_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visibility_windows", x => x.id);
                    table.CheckConstraint("ck_visibility_windows_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_visibility_windows_nights_night_id",
                        column: x => x.night_id,
                        principalTable: "nights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_visibility_windows_targets_target_id",
                        column: x => x.target_id,
                        principalTable: "targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_compatibilities",
                columns: table => new
                {
                    telescope_id = table.Column<int>(type: "integer", nullable: false),
                    instrument_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_compatibilities", x => new { x.instrument_id, x.telescope_id });
                    table.ForeignKey(
                        name: "fk_instrument_compatibilities_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_instrument_compatibilities_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_installations",
                columns: table => new
                {
                    instrument_id = table.Column<int>(type: "integer", nullable: false),
                    night_id = table.Column<int>(type: "integer", nullable: false),
                    telescope_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_installations", x => new { x.night_id, x.instrument_id });
                    table.ForeignKey(
                        name: "fk_instrument_installations_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_instrument_installations_nights_night_id",
                        column: x => x.night_id,
                        principalTable: "nights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_instrument_installations_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assignments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    telescope_id = table.Column<int>(type: "integer", nullable: false),
                    instrument_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignments", x => x.id);
                    table.CheckConstraint("ck_assignments_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_assignments_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_assignments_night_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "night_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_assignments_observation_blocks_observation_block_id",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_assignments_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "dependencies",
                columns: table => new
                {
                    predecessor_id = table.Column<int>(type: "integer", nullable: false),
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    lag_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dependencies", x => new { x.observation_block_id, x.predecessor_id });
                    table.CheckConstraint("ck_dependencies_lag", "lag_minutes >= 0");
                    table.ForeignKey(
                        name: "fk_dependencies_observation_blocks_observation_block_id",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_dependencies_observation_blocks_predecessor_id",
                        column: x => x.predecessor_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_assignments_instrument_id",
                table: "assignments",
                column: "instrument_id");

            migrationBuilder.CreateIndex(
                name: "ix_assignments_observation_block_id",
                table: "assignments",
                column: "observation_block_id");

            migrationBuilder.CreateIndex(
                name: "ix_assignments_plan_id_observation_block_id",
                table: "assignments",
                columns: new[] { "plan_id", "observation_block_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_assignments_telescope_id_start",
                table: "assignments",
                columns: new[] { "telescope_id", "start" });

            migrationBuilder.CreateIndex(
                name: "ix_dependencies_predecessor_id",
                table: "dependencies",
                column: "predecessor_id");

            migrationBuilder.CreateIndex(
                name: "ix_instrument_compatibilities_telescope_id",
                table: "instrument_compatibilities",
                column: "telescope_id");

            migrationBuilder.CreateIndex(
                name: "ix_instrument_installations_instrument_id",
                table: "instrument_installations",
                column: "instrument_id");

            migrationBuilder.CreateIndex(
                name: "ix_instrument_installations_telescope_id",
                table: "instrument_installations",
                column: "telescope_id");

            migrationBuilder.CreateIndex(
                name: "ix_instruments_name",
                table: "instruments",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_instruments_site_id",
                table: "instruments",
                column: "site_id");

            migrationBuilder.CreateIndex(
                name: "ix_night_plans_night_id",
                table: "night_plans",
                column: "night_id");

            migrationBuilder.CreateIndex(
                name: "ux_night_plans_published_night",
                table: "night_plans",
                column: "night_id",
                unique: true,
                filter: "status = 'Published'");

            migrationBuilder.CreateIndex(
                name: "ix_nights_site_id_date",
                table: "nights",
                columns: new[] { "site_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_observation_blocks_program_id",
                table: "observation_blocks",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "ix_observation_blocks_status_program_id",
                table: "observation_blocks",
                columns: new[] { "status", "program_id" });

            migrationBuilder.CreateIndex(
                name: "ix_observation_blocks_target_id",
                table: "observation_blocks",
                column: "target_id");

            migrationBuilder.CreateIndex(
                name: "ix_programs_name",
                table: "programs",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_programs_principal_investigator_id",
                table: "programs",
                column: "principal_investigator_id");

            migrationBuilder.CreateIndex(
                name: "ix_targets_name",
                table: "targets",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_telescopes_site_id_name",
                table: "telescopes",
                columns: new[] { "site_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visibility_windows_night_id_target_id",
                table: "visibility_windows",
                columns: new[] { "night_id", "target_id" });

            migrationBuilder.CreateIndex(
                name: "ix_visibility_windows_target_id",
                table: "visibility_windows",
                column: "target_id");

            migrationBuilder.CreateIndex(
                name: "ix_weather_forecast_hours_site_id_start",
                table: "weather_forecast_hours",
                columns: new[] { "site_id", "start" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assignments");

            migrationBuilder.DropTable(
                name: "dependencies");

            migrationBuilder.DropTable(
                name: "instrument_compatibilities");

            migrationBuilder.DropTable(
                name: "instrument_installations");

            migrationBuilder.DropTable(
                name: "visibility_windows");

            migrationBuilder.DropTable(
                name: "weather_forecast_hours");

            migrationBuilder.DropTable(
                name: "night_plans");

            migrationBuilder.DropTable(
                name: "observation_blocks");

            migrationBuilder.DropTable(
                name: "instruments");

            migrationBuilder.DropTable(
                name: "telescopes");

            migrationBuilder.DropTable(
                name: "nights");

            migrationBuilder.DropTable(
                name: "programs");

            migrationBuilder.DropTable(
                name: "targets");
        }
    }
}