using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Simulation
{
    /// <summary>
    /// A cat placed by the solver, numbered in placement order.
    /// </summary>
    /// <param name="Number">Position on the path, starting at 1.</param>
    /// <param name="Cell">Cell of the cat.</param>
    /// <param name="StepIndex">Index of the <see cref="SolverStepKind.Placed"/> step in the full trace.</param>
    public sealed record PathEntry(int Number, CellPosition Cell, int StepIndex);

    /// <summary>
    /// The branch the solver is exploring: cats on the board, the numbered path of placements and the
    /// cells already tried and abandoned at the current depth. Every applied step can be undone.
    /// </summary>
    public sealed class SearchPath
    {
        private readonly HashSet<CellPosition> _initialGivens;
        private readonly HashSet<CellPosition> _givens = new();
        private readonly HashSet<CellPosition> _cats = new();
        private readonly List<PathEntry> _path = new();
        private readonly List<List<CellPosition>> _tried = new();
        private readonly Stack<Action?> _undo = new();

        /// <summary>
        /// Creates a path that starts with <paramref name="givens"/> on the board.
        /// </summary>
        public SearchPath(IEnumerable<CellPosition> givens)
        {
            ArgumentNullException.ThrowIfNull(givens);

            _initialGivens = givens.ToHashSet();
            Reset();
        }

        /// <summary>
        /// Cats placed by the solver on the current branch, in order.
        /// </summary>
        public IReadOnlyList<PathEntry> Entries => _path;

        /// <summary>
        /// Number of solver placements on the current branch (givens excluded).
        /// </summary>
        public int Depth => _path.Count;

        /// <summary>
        /// All cats on the board, givens included.
        /// </summary>
        public IReadOnlyCollection<CellPosition> Cats => _cats;

        /// <summary>
        /// Cells already tried and abandoned at the current depth, in order.
        /// </summary>
        public IReadOnlyList<CellPosition> TriedHere => _tried[Depth];

        public bool IsCat(CellPosition cell) => _cats.Contains(cell);

        public bool IsGiven(CellPosition cell) => _givens.Contains(cell);

        public bool IsTriedHere(CellPosition cell) => _tried[Depth].Contains(cell);

        /// <summary>
        /// The path number of the cat at <paramref name="cell"/>, or null for givens and empty cells.
        /// </summary>
        public int? NumberOf(CellPosition cell)
        {
            for (var i = _path.Count - 1; i >= 0; i--)
            {
                if (_path[i].Cell == cell)
                {
                    return _path[i].Number;
                }
            }

            return null;
        }

        /// <summary>
        /// Applies <paramref name="step"/> at <paramref name="stepIndex"/> of the full trace.
        /// </summary>
        public void Apply(SolverStepResponse step, int stepIndex)
        {
            ArgumentNullException.ThrowIfNull(step);

            var cell = new CellPosition(step.Row, step.Column);
            _undo.Push(step.Kind switch
            {
                SolverStepKind.Given => AddGiven(cell),
                SolverStepKind.Placed => Place(cell, stepIndex),
                SolverStepKind.Backtracked => Backtrack(cell),
                _ => null,
            });
        }

        /// <summary>
        /// Undoes the step applied last.
        /// </summary>
        public void Undo()
        {
            if (_undo.Count > 0)
            {
                _undo.Pop()?.Invoke();
            }
        }

        /// <summary>
        /// Returns to the start: only the initial givens on the board.
        /// </summary>
        public void Reset()
        {
            _givens.Clear();
            _cats.Clear();
            _path.Clear();
            _tried.Clear();
            _tried.Add(new List<CellPosition>());
            _undo.Clear();

            foreach (var given in _initialGivens)
            {
                _givens.Add(given);
                _cats.Add(given);
            }
        }

        private Action? AddGiven(CellPosition cell)
        {
            if (!_givens.Add(cell))
            {
                return null;
            }

            var wasCat = !_cats.Add(cell);
            return () =>
            {
                _givens.Remove(cell);
                if (!wasCat)
                {
                    _cats.Remove(cell);
                }
            };
        }

        private Action? Place(CellPosition cell, int stepIndex)
        {
            // Some solvers "place" the given cats too; they stay fixed and are not part of the path.
            if (_givens.Contains(cell))
            {
                return null;
            }

            var depth = _path.Count;
            _path.Add(new PathEntry(depth + 1, cell, stepIndex));
            _cats.Add(cell);

            if (_tried.Count == depth + 1)
            {
                _tried.Add(new List<CellPosition>());
            }

            var previousTried = _tried[depth + 1];
            _tried[depth + 1] = new List<CellPosition>();

            return () =>
            {
                _tried[depth + 1] = previousTried;
                _path.RemoveAt(_path.Count - 1);
                _cats.Remove(cell);
            };
        }

        private Action? Backtrack(CellPosition cell)
        {
            if (_givens.Contains(cell))
            {
                return null;
            }

            var index = _path.FindLastIndex(entry => entry.Cell == cell);
            if (index < 0)
            {
                return null;
            }

            var entry = _path[index];
            _path.RemoveAt(index);
            _cats.Remove(cell);
            var tried = _tried[_path.Count];
            tried.Add(cell);

            return () =>
            {
                tried.RemoveAt(tried.Count - 1);
                _path.Insert(index, entry);
                _cats.Add(cell);
            };
        }
    }
}
