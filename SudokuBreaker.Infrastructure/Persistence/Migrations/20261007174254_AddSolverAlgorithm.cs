using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SudokuBreaker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSolverAlgorithm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Puzzles stored before this migration were solved by the backtracking MRV solver.
            migrationBuilder.AddColumn<string>(
                name: "Algorithm",
                table: "Puzzles",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "backtracking-mrv");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Algorithm",
                table: "Puzzles");
        }
    }
}
