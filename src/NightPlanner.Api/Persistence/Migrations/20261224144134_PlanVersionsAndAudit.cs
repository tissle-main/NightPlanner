using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanVersionsAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "last_version",
                table: "night_plans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "audit_entries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    program_id = table.Column<int>(type: "integer", nullable: false),
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cause_block_id = table.Column<int>(type: "integer", nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_entries_observation_blocks_cause_block_id",
                        column: x => x.cause_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_audit_entries_observation_blocks_observation_block_id",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_audit_entries_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plan_versions",
                columns: table => new
                {
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    cause = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    author_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    restored_number = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_versions", x => new { x.plan_id, x.number });
                    table.CheckConstraint("ck_plan_versions_number", "number >= 1");
                    table.CheckConstraint("ck_plan_versions_restored_number", "(cause = 'Rollback') = (restored_number IS NOT NULL) AND restored_number < number");
                    table.ForeignKey(
                        name: "fk_plan_versions_night_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "night_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plan_version_assignments",
                columns: table => new
                {
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    telescope_id = table.Column<int>(type: "integer", nullable: false),
                    instrument_id = table.Column<int>(type: "integer", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_version_assignments", x => new { x.plan_id, x.version_number, x.observation_block_id });
                    table.CheckConstraint("ck_plan_version_assignments_interval", "\"end\" > start");
                    table.ForeignKey(
                        name: "fk_plan_version_assignments_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_plan_version_assignments_observation_blocks_observation_blo",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_plan_version_assignments_plan_versions_plan_id_version_numb",
                        columns: x => new { x.plan_id, x.version_number },
                        principalTable: "plan_versions",
                        principalColumns: new[] { "plan_id", "number" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_version_assignments_telescopes_telescope_id",
                        column: x => x.telescope_id,
                        principalTable: "telescopes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_cause_block_id",
                table: "audit_entries",
                column: "cause_block_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_observation_block_id",
                table: "audit_entries",
                column: "observation_block_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_occurred_at_id",
                table: "audit_entries",
                columns: new[] { "occurred_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_program_id_occurred_at_id",
                table: "audit_entries",
                columns: new[] { "program_id", "occurred_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_user_id_occurred_at_id",
                table: "audit_entries",
                columns: new[] { "user_id", "occurred_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_plan_version_assignments_instrument_id",
                table: "plan_version_assignments",
                column: "instrument_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_version_assignments_observation_block_id",
                table: "plan_version_assignments",
                column: "observation_block_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_version_assignments_telescope_id",
                table: "plan_version_assignments",
                column: "telescope_id");

            //The history of the plans published before this migration is unknown, so it starts with their current state.
            migrationBuilder.Sql("""
                INSERT INTO plan_versions (plan_id, number, cause, created_at)
                SELECT id, 1, 'Publication', published_at FROM night_plans WHERE status <> 'Draft';

                INSERT INTO plan_version_assignments (plan_id, version_number, observation_block_id, telescope_id, instrument_id, start, "end")
                SELECT a.plan_id, 1, a.observation_block_id, a.telescope_id, a.instrument_id, a.start, a."end"
                FROM assignments a JOIN night_plans p ON p.id = a.plan_id
                WHERE p.status <> 'Draft';

                UPDATE night_plans SET last_version = 1 WHERE status <> 'Draft';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_entries");

            migrationBuilder.DropTable(
                name: "plan_version_assignments");

            migrationBuilder.DropTable(
                name: "plan_versions");

            migrationBuilder.DropColumn(
                name: "last_version",
                table: "night_plans");
        }
    }
}