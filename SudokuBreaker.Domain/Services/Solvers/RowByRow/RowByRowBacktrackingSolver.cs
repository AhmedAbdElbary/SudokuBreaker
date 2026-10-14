using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Domain.Services.Solvers.RowByRow
{
    /// <summary>
    /// Plain backtracking solver: places exactly one cat per row, from top to bottom, trying columns left to right.
    /// Simple baseline for comparing against smarter algorithms.
    /// </summary>
    public sealed class RowByRowBacktrackingSolver : ITraceableMeowBreakerSolver
    {
        public SolverAlgorithm Algorithm => SolverAlgorithm.RowByRow;

        public string DisplayName => "Backtracking (row by row)";

        public bool IsDeterministic => true;

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default) =>
            Solve(board, marks, NullSolverStepRecorder.Instance, cancellationToken);

        public Solution? Solve(Board board, PlacedMarks marks, ISolverStepRecorder recorder, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(board);
            ArgumentNullException.ThrowIfNull(recorder);
            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            var search = new RowSearch(board, marks, recorder);
            return search.Run(cancellationToken)
                ? Solution.Create(board, search.Cats())
                : null;
        }

        private sealed class RowSearch
        {
            private const int NoCat = -1;

            private readonly Board _board;
            private readonly PlacedMarks _marks;
            private readonly ISolverStepRecorder _recorder;
            private readonly int _size;
            private readonly int?[] _givenColumnInRow;
            private readonly int[] _catColumnInRow;
            private readonly bool[] _columnHasCat;
            private readonly HashSet<RegionId> _regionsWithCat = new HashSet<RegionId>();

            public RowSearch(Board board, PlacedMarks marks, ISolverStepRecorder recorder)
            {
                _board = board;
                _marks = marks;
                _recorder = recorder;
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
                    var reason = RejectionOf(cell);
                    if (reason != RejectionReason.None)
                    {
                        if (_recorder.IsEnabled)
                        {
                            _recorder.Record(SolverStep.Rejected(cell, reason));
                        }

                        continue;
                    }

                    Place(cell);
                    if (_recorder.IsEnabled)
                    {
                        _recorder.Record(SolverStep.Placed(cell));
                    }

                    if (PlaceRow(row + 1, cancellationToken))
                    {
                        return true;
                    }

                    Remove(cell);
                    if (_recorder.IsEnabled)
                    {
                        _recorder.Record(SolverStep.Backtracked(cell));
                    }
                }

                if (_recorder.IsEnabled)
                {
                    _recorder.Record(SolverStep.DeadEnd(new CellPosition(row, _givenColumnInRow[row] ?? 0)));
                }

                return false;
            }

            private IEnumerable<int> CandidateColumns(int row) =>
                _givenColumnInRow[row] is int given
                    ? new[] { given }
                    : Enumerable.Range(0, _size);

            private RejectionReason RejectionOf(CellPosition cell)
            {
                if (_marks[cell] == CellMark.Crossed)
                {
                    return RejectionReason.Crossed;
                }

                if (_columnHasCat[cell.Column])
                {
                    return RejectionReason.Column;
                }

                if (_regionsWithCat.Contains(_board.RegionAt(cell)))
                {
                    return RejectionReason.Region;
                }

                // One cat per row, so only the cat in the row above can touch this one.
                if (cell.Row > 0)
                {
                    var columnAbove = _catColumnInRow[cell.Row - 1];
                    if (Math.Abs(columnAbove - cell.Column) <= 1)
                    {
                        return RejectionReason.Touching;
                    }
                }

                return RejectionReason.None;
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
