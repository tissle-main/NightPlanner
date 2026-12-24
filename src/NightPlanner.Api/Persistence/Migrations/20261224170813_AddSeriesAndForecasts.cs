using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSeriesAndForecasts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "first_night",
                table: "observation_blocks",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "last_night",
                table: "observation_blocks",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "series_id",
                table: "observation_blocks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "series_index",
                table: "observation_blocks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancel_requested_at",
                table: "background_jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "progress",
                table: "background_jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "cadence_series",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    program_id = table.Column<int>(type: "integer", nullable: false),
                    instance_count = table.Column<int>(type: "integer", nullable: false),
                    period_nights = table.Column<int>(type: "integer", nullable: false),
                    tolerance_nights = table.Column<int>(type: "integer", nullable: false),
                    anchor_night = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cadence_series", x => x.id);
                    table.CheckConstraint("ck_cadence_series_instances", "instance_count BETWEEN 2 AND 20");
                    table.CheckConstraint("ck_cadence_series_period", "period_nights BETWEEN 1 AND 30");
                    table.CheckConstraint("ck_cadence_series_tolerance", "tolerance_nights >= 0 AND 2 * tolerance_nights < period_nights");
                    table.ForeignKey(
                        name: "fk_cadence_series_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    recipient_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    program_id = table.Column<int>(type: "integer", nullable: false),
                    series_id = table.Column<int>(type: "integer", nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_notifications_cadence_series_series_id",
                        column: x => x.series_id,
                        principalTable: "cadence_series",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notifications_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_observation_blocks_series_id_series_index",
                table: "observation_blocks",
                columns: new[] { "series_id", "series_index" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_observation_blocks_series",
                table: "observation_blocks",
                sql: "num_nulls(series_id, series_index, first_night, last_night) IN (0, 4) AND first_night <= last_night");

            migrationBuilder.AddCheckConstraint(
                name: "ck_background_jobs_progress",
                table: "background_jobs",
                sql: "progress BETWEEN 0 AND 100");

            migrationBuilder.CreateIndex(
                name: "ix_cadence_series_program_id",
                table: "cadence_series",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_program_id",
                table: "notifications",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_id_id",
                table: "notifications",
                columns: new[] { "recipient_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_series_id",
                table: "notifications",
                column: "series_id");

            migrationBuilder.AddForeignKey(
                name: "fk_observation_blocks_cadence_series_series_id",
                table: "observation_blocks",
                column: "series_id",
                principalTable: "cadence_series",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_observation_blocks_cadence_series_series_id",
                table: "observation_blocks");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "cadence_series");

            migrationBuilder.DropIndex(
                name: "ix_observation_blocks_series_id_series_index",
                table: "observation_blocks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_observation_blocks_series",
                table: "observation_blocks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_background_jobs_progress",
                table: "background_jobs");

            migrationBuilder.DropColumn(
                name: "first_night",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "last_night",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "series_id",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "series_index",
                table: "observation_blocks");

            migrationBuilder.DropColumn(
                name: "cancel_requested_at",
                table: "background_jobs");

            migrationBuilder.DropColumn(
                name: "progress",
                table: "background_jobs");
        }
    }
}