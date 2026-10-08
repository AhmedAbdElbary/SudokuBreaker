namespace SudokuBreaker.Application.Puzzles.Dtos
{
    public enum CellMarkDto
    {
        None = 0,
        Cat = 1,
        Crossed = 2
    }

    public sealed record CellPositionDto(int Row, int Column);

    public sealed record PlacedMarkDto(int Row, int Column, CellMarkDto Mark);

    /// <summary>
    /// Result of solving a puzzle, flattened for the UI.
    /// </summary>
    public sealed record PuzzleDto(
        Guid Id,
        string Fingerprint,
        string Status,
        string Algorithm,
        int Size,
        int[][] Regions,
        IReadOnlyList<PlacedMarkDto> Marks,
        IReadOnlyList<CellPositionDto> Cats,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SolvedAt,
        double? SolveDurationMs,
        bool FromCache);

    /// <param name="Id">Stable algorithm id sent back in <c>SolvePuzzleCommand.Algorithm</c>.</param>
    /// <param name="DisplayName">Human-readable name for the UI.</param>
    public sealed record SolverAlgorithmDto(string Id, string DisplayName);

    /// <summary>
    /// Algorithms a client may choose from, with the one used when none is given.
    /// </summary>
    public sealed record SolverAlgorithmsDto(string Default, IReadOnlyList<SolverAlgorithmDto> Algorithms);
}
