using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Services.Solvers.RowByRow
{
    /// <summary>
    /// Plain backtracking solver: places exactly one cat per row, from top to bottom, trying columns left to right.
    /// Simple baseline for comparing against smarter algorithms.
    /// </summary>
    public sealed class RowByRowBacktrackingSolver : IMeowDokuSolver
    {
        public SolverAlgorithm Algorithm => SolverAlgorithm.RowByRow;

        public string DisplayName => "Backtracking (row by row)";

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(board);
            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            var search = new RowSearch(board, marks);
            return search.Run(cancellationToken)
                ? Solution.Create(board, search.Cats())
                : null;
        }

        private sealed class RowSearch
        {
            private const int NoCat = -1;

            private readonly Board _board;
            private readonly PlacedMarks _marks;
            private readonly int _size;
            private readonly int?[] _givenColumnInRow;
            private readonly int[] _catColumnInRow;
            private readonly bool[] _columnHasCat;
            private readonly HashSet<RegionId> _regionsWithCat = new HashSet<RegionId>();

            public RowSearch(Board board, PlacedMarks marks)
            {
                _board = board;
                _marks = marks;
                _size = board.Size;
                _givenColumnInRow = new int?[_size];
                _catColumnInRow = Enumerable.Repeat(NoCat, _size).ToArray();
                _columnHasCat = new bool[_size];

                foreach (var cat in marks.Cats)
                {
                    _givenColumnInRow[cat.Row] = cat.Column;
                }
            }

            public bool Run(CancellationToken cancellationToken) => PlaceRow(0, cancellationToken);

            public IReadOnlyList<CellPosition> Cats() =>
                Enumerable.Range(0, _size).Select(row => new CellPosition(row, _catColumnInRow[row])).ToArray();

            private bool PlaceRow(int row, CancellationToken cancellationToken)
            {
                if (row == _size)
                {
                    return true;
                }

                cancellationToken.ThrowIfCancellationRequested();

                foreach (var column in CandidateColumns(row))
                {
                    var cell = new CellPosition(row, column);
                    if (!CanPlace(cell))
                    {
                        continue;
                    }

                    Place(cell);
                    if (PlaceRow(row + 1, cancellationToken))
                    {
                        return true;
                    }

                    Remove(cell);
                }

                return false;
            }

            private IEnumerable<int> CandidateColumns(int row) =>
                _givenColumnInRow[row] is int given
                    ? new[] { given }
                    : Enumerable.Range(0, _size);

            private bool CanPlace(CellPosition cell)
            {
                if (_marks[cell] == CellMark.Crossed)
                {
                    return false;
                }

                if (_columnHasCat[cell.Column] || _regionsWithCat.Contains(_board.RegionAt(cell)))
                {
                    return false;
                }

                // One cat per row, so only the cat in the row above can touch this one.
                if (cell.Row > 0)
                {
                    var columnAbove = _catColumnInRow[cell.Row - 1];
                    if (Math.Abs(columnAbove - cell.Column) <= 1)
                    {
                        return false;
                    }
                }

                return true;
            }

            private void Place(CellPosition cell)
            {
                _catColumnInRow[cell.Row] = cell.Column;
                _columnHasCat[cell.Column] = true;
                _regionsWithCat.Add(_board.RegionAt(cell));
            }

            private void Remove(CellPosition cell)
            {
                _catColumnInRow[cell.Row] = NoCat;
                _columnHasCat[cell.Column] = false;
                _regionsWithCat.Remove(_board.RegionAt(cell));
            }
        }
    }
}
