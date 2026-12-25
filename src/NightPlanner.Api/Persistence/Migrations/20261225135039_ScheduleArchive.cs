using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScheduleArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "archived_assignments",
                columns: table => new
                {
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    telescope_id = table.Column<int>(type: "integer", nullable: false),
                    instrument_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_archived_assignments", x => x.observation_block_id);
                    table.CheckConstraint("ck_archived_assignments_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_archived_assignments_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_archived_assignments_observation_blocks_observation_block_id",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_archived_assignments_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_archived_assignments_instrument_id_start",
                table: "archived_assignments",
                columns: new[] { "instrument_id", "start" });

            migrationBuilder.CreateIndex(
                name: "ix_archived_assignments_telescope_id_start",
                table: "archived_assignments",
                columns: new[] { "telescope_id", "start" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "archived_assignments");
        }
    }
}