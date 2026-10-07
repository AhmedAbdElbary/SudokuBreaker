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
        int Size,
        int[][] Regions,
        IReadOnlyList<PlacedMarkDto> Marks,
        IReadOnlyList<CellPositionDto> Cats,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SolvedAt,
        double? SolveDurationMs,
        bool FromCache);
}
