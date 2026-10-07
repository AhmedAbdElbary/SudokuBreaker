using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Cat positions that satisfy every rule for a given board.
    /// </summary>
    public sealed class Solution
    {
        private readonly HashSet<CellPosition> _catLookup;

        private Solution(IReadOnlyList<CellPosition> cats)
        {
            Cats = cats;
            _catLookup = new HashSet<CellPosition>(cats);
        }

        /// <summary>
        /// Cat positions ordered by row.
        /// </summary>
        public IReadOnlyList<CellPosition> Cats { get; }

        public static Solution Create(Board board, IEnumerable<CellPosition> cats)
        {
            var ordered = (cats ?? throw new InvalidSolutionException("Cat positions are required."))
                .OrderBy(p => p.Row)
                .ThenBy(p => p.Column)
                .ToArray();

            if (ordered.Length != board.Size)
            {
                throw new InvalidSolutionException($"A solution must contain exactly {board.Size} cats, but had {ordered.Length}.");
            }

            if (ordered.Any(p => !board.Contains(p)))
            {
                throw new InvalidSolutionException("A cat is placed outside the board.");
            }

            if (ordered.Select(p => p.Row).Distinct().Count() != board.Size)
            {
                throw new InvalidSolutionException("Each row must contain exactly one cat.");
            }

            if (ordered.Select(p => p.Column).Distinct().Count() != board.Size)
            {
                throw new InvalidSolutionException("Each column must contain exactly one cat.");
            }

            if (ordered.Select(board.RegionAt).Distinct().Count() != board.Size)
            {
                throw new InvalidSolutionException("Each region must contain exactly one cat.");
            }

            for (var i = 1; i < ordered.Length; i++)
            {
                if (ordered[i].IsAdjacentTo(ordered[i - 1]))
                {
                    throw new InvalidSolutionException($"Cats at {ordered[i - 1]} and {ordered[i]} are touching.");
                }
            }

            return new Solution(ordered);
        }

        public bool HasCatAt(CellPosition position) => _catLookup.Contains(position);

        /// <summary>
        /// Rebuilds a solution that was validated before being stored.
        /// </summary>
        internal static Solution Restore(IEnumerable<CellPosition> cats) =>
            new Solution(cats.OrderBy(p => p.Row).ThenBy(p => p.Column).ToArray());

        /// <summary>
        /// Final mark of a cell: a cat, or crossed for every other cell.
        /// </summary>
        public CellMark MarkAt(CellPosition position) => HasCatAt(position) ? CellMark.Cat : CellMark.Crossed;

        /// <summary>
        /// True when every placed cat is part of the solution and no cat lands on a crossed cell.
        /// </summary>
        public bool IsConsistentWith(PlacedMarks marks) =>
            marks.Cats.All(HasCatAt) && !marks.Crossed.Any(HasCatAt);
    }
}
