using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SudokuBreaker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPuzzleTraces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PuzzleTraces",
                columns: table => new
                {
                    PuzzleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BoardSize = table.Column<int>(type: "INTEGER", nullable: false),
                    StepsJson = table.Column<string>(type: "TEXT", nullable: false),
                    TotalSteps = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PuzzleTraces", x => x.PuzzleId);
                    table.ForeignKey(
                        name: "FK_PuzzleTraces_Puzzles_PuzzleId",
                        column: x => x.PuzzleId,
                        principalTable: "Puzzles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PuzzleTraces");
        }
    }
}
