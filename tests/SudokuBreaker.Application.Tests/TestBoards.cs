namespace SudokuBreaker.Application.Tests
{
    internal static class TestBoards
    {
        /// <summary>
        /// Level 337: G=0 P=1 T=2 V=3 B=4 L=5 Y=6 O=7 S=8.
        /// </summary>
        public static readonly int[][] Level337 =
        {
            new[] { 0, 0, 1, 1, 2, 2, 2, 2, 2 },
            new[] { 3, 0, 0, 1, 2, 4, 4, 4, 2 },
            new[] { 3, 0, 0, 1, 1, 4, 2, 4, 2 },
            new[] { 3, 3, 1, 1, 4, 4, 2, 2, 2 },
            new[] { 3, 1, 1, 4, 4, 5, 5, 2, 6 },
            new[] { 3, 3, 1, 4, 4, 4, 4, 4, 6 },
            new[] { 3, 1, 1, 1, 1, 7, 4, 6, 6 },
            new[] { 3, 1, 3, 1, 8, 7, 4, 4, 4 },
            new[] { 3, 3, 3, 7, 7, 7, 7, 7, 7 },
        };

        public static readonly int[][] Unsolvable5x5 =
        {
            new[] { 0, 1, 2, 2, 2 },
            new[] { 2, 2, 2, 2, 2 },
            new[] { 3, 3, 3, 3, 3 },
            new[] { 4, 4, 4, 4, 4 },
            new[] { 4, 4, 4, 4, 4 },
        };

        /// <summary>
        /// Same layout as <paramref name="regions"/> with every region id changed.
        /// </summary>
        public static int[][] Renumbered(int[][] regions) =>
            regions.Select(row => row.Select(id => 100 + id * 7).ToArray()).ToArray();
    }
}
