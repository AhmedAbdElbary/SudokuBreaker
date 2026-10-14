using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv
{
    /// <summary>
    /// Backtracking solver that always fills the region with the fewest remaining candidates first.
    /// </summary>
    public sealed class BacktrackingMeowBreakerSolver : ITraceableMeowBreakerSolver
    {
        public SolverAlgorithm Algorithm => SolverAlgorithm.BacktrackingMrv;

        public string DisplayName => "Backtracking (fewest candidates first)";

        public bool IsDeterministic => true;

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default) =>
            Solve(board, marks, NullSolverStepRecorder.Instance, cancellationToken);

        public Solution? Solve(Board board, PlacedMarks marks, ISolverStepRecorder recorder, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(board);
            ArgumentNullException.ThrowIfNull(recorder);
            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            var state = new SearchState(board, marks, recorder);
            foreach (var cat in marks.Cats)
            {
                if (!state.CanPlace(cat))
                {
                    return null;
                }

                state.Place(cat);
                if (recorder.IsEnabled)
                {
                    recorder.Record(SolverStep.Given(cat));
                }
            }

            return state.Search(cancellationToken) ? Solution.Create(board, state.Cats) : null;
        }

        private sealed class SearchState
        {
            private readonly ISolverStepRecorder _recorder;
            private readonly int _size;
            private readonly int[,] _regionIndex;
            private readonly List<CellPosition>[] _regionCells;
            private readonly bool[,] _crossed;
            private readonly int[,] _touchingCats;
            private readonly List<CellPosition> _cats = new List<CellPosition>();
            private readonly bool[] _rowHasCat;
            private readonly bool[] _columnHasCat;
            private readonly bool[] _regionHasCat;

            public SearchState(Board board, PlacedMarks marks, ISolverStepRecorder recorder)
            {
                _recorder = recorder;
                _size = board.Size;
                _regionIndex = new int[_size, _size];
                _regionCells = new List<CellPosition>[_size];
                _crossed = new bool[_size, _size];
                _touchingCats = new int[_size, _size];
                _rowHasCat = new bool[_size];
                _columnHasCat = new bool[_size];
                _regionHasCat = new bool[_size];

                var indexes = new Dictionary<RegionId, int>();
                foreach (var region in board.Regions)
                {
                    _regionCells[indexes.Count] = new List<CellPosition>();
                    indexes[region] = indexes.Count;
                }

                foreach (var cell in board.Cells())
                {
                    var index = indexes[board.RegionAt(cell)];
                    _regionIndex[cell.Row, cell.Column] = index;
                    _regionCells[index].Add(cell);
                }

                foreach (var cell in marks.Crossed)
                {
                    _crossed[cell.Row, cell.Column] = true;
                }
            }

            public IReadOnlyList<CellPosition> Cats => _cats;

            public bool CanPlace(CellPosition cell) => RejectionOf(cell) == RejectionReason.None;

            public void Place(CellPosition cell)
            {
                SetOccupied(cell, true);
                UpdateNeighbours(cell, 1);
                _cats.Add(cell);
            }

            public bool Search(CancellationToken cancellationToken)
            {
                if (_cats.Count == _size)
                {
                    return true;
                }

                cancellationToken.ThrowIfCancellationRequested();

                List<CellPosition>? bestCandidates = null;
                for (var region = 0; region < _size; region++)
                {
                    if (_regionHasCat[region])
                    {
                        continue;
                    }

                    var candidates = _regionCells[region].Where(Check).ToList();
                    if (candidates.Count == 0)
                    {
                        if (_recorder.IsEnabled)
                        {
                            _recorder.Record(SolverStep.DeadEnd(_regionCells[region][0]));
                        }

                        return false;
                    }

                    if (bestCandidates is null || candidates.Count < bestCandidates.Count)
                    {
                        bestCandidates = candidates;
                    }
                }

                foreach (var candidate in bestCandidates!)
                {
                    Place(candidate);
                    if (_recorder.IsEnabled)
                    {
                        _recorder.Record(SolverStep.Placed(candidate));
                    }

                    if (Search(cancellationToken))
                    {
                        return true;
                    }

                    Remove(candidate);
                    if (_recorder.IsEnabled)
                    {
                        _recorder.Record(SolverStep.Backtracked(candidate));
                    }
                }

                return false;
            }

            /// <summary>
            /// Rule check used while scanning regions; reports the outcome when recording.
            /// </summary>
            private bool Check(CellPosition cell)
            {
                var reason = RejectionOf(cell);
                if (_recorder.IsEnabled)
                {
                    _recorder.Record(reason == RejectionReason.None
                        ? SolverStep.Candidate(cell)
                        : SolverStep.Rejected(cell, reason));
                }

                return reason == RejectionReason.None;
            }

            private RejectionReason RejectionOf(CellPosition cell)
            {
                if (_crossed[cell.Row, cell.Column])
                {
                    return RejectionReason.Crossed;
                }

                if (_rowHasCat[cell.Row])
                {
                    return RejectionReason.Row;
                }

                if (_columnHasCat[cell.Column])
                {
                    return RejectionReason.Column;
                }

                if (_regionHasCat[RegionOf(cell)])
                {
                    return RejectionReason.Region;
                }

                return _touchingCats[cell.Row, cell.Column] > 0 ? RejectionReason.Touching : RejectionReason.None;
            }

            private void Remove(CellPosition cell)
            {
                _cats.RemoveAt(_cats.Count - 1);
                UpdateNeighbours(cell, -1);
                SetOccupied(cell, false);
            }

            private int RegionOf(CellPosition cell) => _regionIndex[cell.Row, cell.Column];

            private void SetOccupied(CellPosition cell, bool hasCat)
            {
                _rowHasCat[cell.Row] = hasCat;
                _columnHasCat[cell.Column] = hasCat;
                _regionHasCat[RegionOf(cell)] = hasCat;
            }

            private void UpdateNeighbours(CellPosition cell, int delta)
            {
                for (var row = Math.Max(0, cell.Row - 1); row <= Math.Min(_size - 1, cell.Row + 1); row++)
                {
                    for (var column = Math.Max(0, cell.Column - 1); column <= Math.Min(_size - 1, cell.Column + 1); column++)
                    {
                        _touchingCats[row, column] += delta;
                    }
                }
            }
        }
    }
}
