using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv
{
    /// <summary>
    /// Backtracking solver that always fills the region with the fewest remaining candidates first.
    /// </summary>
    public sealed class BacktrackingMeowDokuSolver : IMeowDokuSolver
    {
        public SolverAlgorithm Algorithm => SolverAlgorithm.BacktrackingMrv;

        public string DisplayName => "Backtracking (fewest candidates first)";

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(board);
            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            var state = new SearchState(board, marks);
            foreach (var cat in marks.Cats)
            {
                if (!state.CanPlace(cat))
                {
                    return null;
                }

                state.Place(cat);
            }

            return state.Search(cancellationToken) ? Solution.Create(board, state.Cats) : null;
        }

        private sealed class SearchState
        {
            private readonly int _size;
            private readonly int[,] _regionIndex;
            private readonly List<CellPosition>[] _regionCells;
            private readonly bool[,] _crossed;
            private readonly int[,] _touchingCats;
            private readonly List<CellPosition> _cats = new List<CellPosition>();
            private readonly bool[] _rowHasCat;
            private readonly bool[] _columnHasCat;
            private readonly bool[] _regionHasCat;

            public SearchState(Board board, PlacedMarks marks)
            {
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

            public bool CanPlace(CellPosition cell) =>
                !_rowHasCat[cell.Row]
                && !_columnHasCat[cell.Column]
                && !_regionHasCat[RegionOf(cell)]
                && !_crossed[cell.Row, cell.Column]
                && _touchingCats[cell.Row, cell.Column] == 0;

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

                    var candidates = _regionCells[region].Where(CanPlace).ToList();
                    if (candidates.Count == 0)
                    {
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
                    if (Search(cancellationToken))
                    {
                        return true;
                    }

                    Remove(candidate);
                }

                return false;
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
