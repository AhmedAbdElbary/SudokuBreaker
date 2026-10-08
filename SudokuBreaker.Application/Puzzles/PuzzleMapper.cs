using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Application.Puzzles
{
    internal static class PuzzleMapper
    {
        public static PuzzleDto ToDto(Puzzle puzzle, bool fromCache) =>
            new PuzzleDto(
                puzzle.Id,
                puzzle.Fingerprint.Value,
                puzzle.Status.ToString(),
                puzzle.Algorithm.Value,
                puzzle.Board.Size,
                puzzle.Board.ToArray(),
                puzzle.Marks.Marks
                    .OrderBy(m => m.Key.Row)
                    .ThenBy(m => m.Key.Column)
                    .Select(m => new PlacedMarkDto(m.Key.Row, m.Key.Column, (CellMarkDto)m.Value))
                    .ToArray(),
                puzzle.Solution?.Cats.Select(c => new CellPositionDto(c.Row, c.Column)).ToArray()
                    ?? Array.Empty<CellPositionDto>(),
                puzzle.CreatedAt,
                puzzle.SolvedAt,
                puzzle.SolveDuration?.TotalMilliseconds,
                fromCache);

        public static Board ToBoard(IReadOnlyList<IReadOnlyList<int>>? regions) => new Board(regions!);

        public static PlacedMarks ToPlacedMarks(IEnumerable<PlacedMarkDto>? marks) =>
            marks is null
                ? PlacedMarks.None
                : new PlacedMarks(marks.Select(m =>
                    new KeyValuePair<CellPosition, CellMark>(new CellPosition(m.Row, m.Column), (CellMark)m.Mark)));
    }
}
