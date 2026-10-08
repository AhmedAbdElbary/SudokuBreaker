using SudokuBreaker.Application.Puzzles.Dtos;

namespace SudokuBreaker.Application.Puzzles.Commands
{
    /// <param name="Regions">N x N matrix of region ids (any non-negative numbers, one per color).</param>
    /// <param name="Marks">Cats/crosses already on the board; used only when <paramref name="RespectPlacedMarks"/> is true.</param>
    /// <param name="RespectPlacedMarks">True to keep the given marks, false to solve the empty board.</param>
    /// <param name="Algorithm">Id of the solver algorithm; null or empty uses the configured default.</param>
    public sealed record SolvePuzzleCommand(
        IReadOnlyList<IReadOnlyList<int>> Regions,
        IReadOnlyList<PlacedMarkDto>? Marks = null,
        bool RespectPlacedMarks = false,
        string? Algorithm = null);
}
