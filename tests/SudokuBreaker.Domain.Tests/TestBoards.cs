using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Tests
{
    internal static class TestBoards
    {
        /// <summary>
        /// Level 337 from the MeowBreaker screenshot. Letters are colors:
        /// G green, P pink, T teal, V violet, B blue, L light pink, Y yellow, O orange, S steel blue.
        /// </summary>
        public static readonly string[] Level337 =
        {
            "GGPPTTTTT",
            "VGGPTBBBT",
            "VGGPPBTBT",
            "VVPPBBTTT",
            "VPPBBLLTY",
            "VVPBBBBBY",
            "VPPPPOBYY",
            "VPVPSOBBB",
            "VVVOOOOOO",
        };

        /// <summary>
        /// Two single-cell regions side by side in the same row, so no solution exists.
        /// </summary>
        public static readonly string[] Unsolvable5x5 =
        {
            "ABCCC",
            "CCCCC",
            "DDDDD",
            "EEEEE",
            "EEEEE",
        };

        /// <summary>
        /// Builds a board from rows of letters; each distinct letter becomes a region id.
        /// </summary>
        public static Board FromLetters(params string[] rows) => FromLetters(rows, letter => letter);

        /// <summary>
        /// Builds a board using <paramref name="idOf"/> to choose the region id of each letter.
        /// </summary>
        public static Board FromLetters(string[] rows, Func<char, int> idOf) =>
            new Board(rows.Select(r => (IReadOnlyList<int>)r.Select(idOf).ToArray()).ToArray());

        public static PlacedMarks Marks(params (int Row, int Column, CellMark Mark)[] marks) =>
            new PlacedMarks(marks.Select(m => new KeyValuePair<CellPosition, CellMark>(new CellPosition(m.Row, m.Column), m.Mark)));

        /// <summary>
        /// Checks every game rule independently of the domain's own validation.
        /// </summary>
        public static void AssertFollowsRules(Board board, IReadOnlyList<CellPosition> cats)
        {
            Assert.Equal(board.Size, cats.Count);
            Assert.Equal(board.Size, cats.Select(c => c.Row).Distinct().Count());
            Assert.Equal(board.Size, cats.Select(c => c.Column).Distinct().Count());
            Assert.Equal(board.Size, cats.Select(board.RegionAt).Distinct().Count());

            foreach (var a in cats)
            {
                foreach (var b in cats.Where(b => b != a))
                {
                    Assert.False(
                        Math.Abs(a.Row - b.Row) <= 1 && Math.Abs(a.Column - b.Column) <= 1,
                        $"Cats at {a} and {b} are touching.");
                }
            }
        }
    }
}
