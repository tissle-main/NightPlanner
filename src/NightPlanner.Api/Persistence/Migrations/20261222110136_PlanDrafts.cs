using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanDrafts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "strategy",
                table: "night_plans",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "unscheduled_plan_blocks",
                columns: table => new
                {
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    observation_block_id = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unscheduled_plan_blocks", x => new { x.plan_id, x.observation_block_id });
                    table.ForeignKey(
                        name: "fk_unscheduled_plan_blocks_night_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "night_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_unscheduled_plan_blocks_observation_blocks_observation_bloc",
                        column: x => x.observation_block_id,
                        principalTable: "observation_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_unscheduled_plan_blocks_observation_block_id",
                table: "unscheduled_plan_blocks",
                column: "observation_block_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "unscheduled_plan_blocks");

            migrationBuilder.DropColumn(
                name: "strategy",
                table: "night_plans");
        }
    }
}