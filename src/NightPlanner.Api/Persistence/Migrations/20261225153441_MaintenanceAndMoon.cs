using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MaintenanceAndMoon : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "max_moon_illumination",
                table: "observation_blocks",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "min_moon_distance_deg",
                table: "observation_blocks",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "maintenance_windows",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    telescope_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_maintenance_windows", x => x.id);
                    table.CheckConstraint("ck_maintenance_windows_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_maintenance_windows_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "moon_hours",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    site_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_up = table.Column<bool>(type: "boolean", nullable: false),
                    illumination = table.Column<decimal>(type: "numeric", nullable: false),
                    right_ascension_deg = table.Column<double>(type: "double precision", nullable: false),
                    declination_deg = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_moon_hours", x => x.id);
                    table.CheckConstraint("ck_moon_hours_declination", "declination_deg BETWEEN -90 AND 90");
                    table.CheckConstraint("ck_moon_hours_illumination", "illumination BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_moon_hours_right_ascension", "right_ascension_deg >= 0 AND right_ascension_deg < 360");
                    table.ForeignKey(
                        name: "fk_moon_hours_sites_site_id",
                        column: x => x.site_id,
                        principalTable: "sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_observation_blocks_max_moon_illumination",
                table: "observation_blocks",
                sql: "max_moon_illumination BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_observation_blocks_min_moon_distance",
                table: "observation_blocks",
                sql: "min_moon_distance_deg BETWEEN 0 AND 180");

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_windows_telescope_id_start",
                table: "maintenance_windows",
                columns: new[] { "telescope_id", "start" });

            migrationBuilder.CreateIndex(
                name: "ix_moon_hours_site_id_start",
                table: "moon_hours",
                columns: new[] { "site_id", "start" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "maintenance_windows");

            migrationBuilder.DropTable(
                name: "moon_hours");

            migrationBuilder.DropCheckConstraint(
                name: "ck_observation_blocks_max_moon_illumination",
                table: "observation_blocks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_observation_blocks_min_moon_distance",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "max_moon_illumination",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "min_moon_distance_deg",
                table: "observation_blocks");
        }
    }
}