using System.Text.Json;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// JSON shapes used to store domain value objects in text columns.
    /// </summary>
    internal static class PuzzleJson
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        public static string FromBoard(Board board) => JsonSerializer.Serialize(board.ToArray(), Options);

        public static Board ToBoard(string json) =>
            new Board(JsonSerializer.Deserialize<int[][]>(json, Options)!);

        public static string FromMarks(PlacedMarks marks) =>
            JsonSerializer.Serialize(
                marks.Marks
                    .OrderBy(m => m.Key.Row)
                    .ThenBy(m => m.Key.Column)
                    .Select(m => new StoredMark(m.Key.Row, m.Key.Column, m.Value)),
                Options);

        public static PlacedMarks ToMarks(string json) =>
            new PlacedMarks(JsonSerializer.Deserialize<StoredMark[]>(json, Options)!
                .Select(m => new KeyValuePair<CellPosition, CellMark>(new CellPosition(m.Row, m.Column), m.Mark)));

        public static string FromSolution(Solution solution) =>
            JsonSerializer.Serialize(solution.Cats.Select(c => new[] { c.Row, c.Column }), Options);

        public static Solution ToSolution(string json) =>
            Solution.Restore(JsonSerializer.Deserialize<int[][]>(json, Options)!.Select(c => new CellPosition(c[0], c[1])));

        private sealed record StoredMark(int Row, int Column, CellMark Mark);
    }
}
