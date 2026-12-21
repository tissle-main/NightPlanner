using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NightPlanner.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CapabilityNameLength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string[]>(
                name: "required_capabilities",
                table: "observation_blocks",
                type: "character varying(64)[]",
                nullable: false,
                oldClrType: typeof(string[]),
                oldType: "text[]");

            migrationBuilder.AlterColumn<string[]>(
                name: "capabilities",
                table: "instruments",
                type: "character varying(64)[]",
                nullable: false,
                oldClrType: typeof(string[]),
                oldType: "text[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string[]>(
                name: "required_capabilities",
                table: "observation_blocks",
                type: "text[]",
                nullable: false,
                oldClrType: typeof(string[]),
                oldType: "character varying(64)[]");

            migrationBuilder.AlterColumn<string[]>(
                name: "capabilities",
                table: "instruments",
                type: "text[]",
                nullable: false,
                oldClrType: typeof(string[]),
                oldType: "character varying(64)[]");
        }
    }
}