using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Simulation
{
    /// <summary>
    /// How the reason behind a cross is shown on the board. Tooltips are always available.
    /// </summary>
    public enum ReasonStyle
    {
        /// <summary>Each reason has its own cross color.</summary>
        Colors,

        /// <summary>A small letter badge: R (row), C (column), G (region), T (touching).</summary>
        Letters,

        /// <summary>Crosses only.</summary>
        Plain
    }

    /// <summary>
    /// A cell that cannot hold a cat.
    /// </summary>
    /// <param name="Cell">The crossed cell.</param>
    /// <param name="Reason">Why the cell is ruled out.</param>
    /// <param name="Blocker">The cat that rules the cell out, or null for cells crossed out on the puzzle.</param>
    /// <param name="IsChecked">True when the solver actually tried the cell and rejected it; false when the cross follows from the cats on the board.</param>
    public sealed record CellCross(CellPosition Cell, RejectionReason Reason, CellPosition? Blocker, bool IsChecked);

    /// <summary>
    /// Works out which cells are ruled out and why: crosses that follow from the cats on the board,
    /// and crosses for cells the solver actually rejected. A rejected cell keeps its cross until the
    /// cat that blocked it is removed. Every applied step can be undone.
    /// </summary>
    public sealed class ExclusionMap
    {
        private static readonly RejectionReason[] ReasonOrder =
        {
            RejectionReason.Row, RejectionReason.Column, RejectionReason.Region, RejectionReason.Touching
        };

        private readonly int[][] _regions;
        private readonly HashSet<CellPosition> _crossedOnPuzzle;
        private readonly Dictionary<CellPosition, CellCross> _checked = new();
        private readonly Stack<Action?> _undo = new();

        /// <summary>
        /// Creates a map for a board with <paramref name="regions"/> and the cells crossed out on the puzzle.
        /// </summary>
        public ExclusionMap(int[][] regions, IEnumerable<CellPosition> crossedOnPuzzle)
        {
            ArgumentNullException.ThrowIfNull(regions);
            ArgumentNullException.ThrowIfNull(crossedOnPuzzle);

            _regions = regions;
            _crossedOnPuzzle = crossedOnPuzzle.ToHashSet();
        }

        public int Size => _regions.Length;

        public int RegionAt(CellPosition cell) => _regions[cell.Row][cell.Column];

        /// <summary>
        /// The cross on <paramref name="cell"/> given the <paramref name="cats"/> on the board, or null when the cell is free or holds a cat.
        /// </summary>
        public CellCross? CrossAt(CellPosition cell, IReadOnlyCollection<CellPosition> cats)
        {
            ArgumentNullException.ThrowIfNull(cats);

            if (cats.Contains(cell))
            {
                return null;
            }

            if (_crossedOnPuzzle.Contains(cell))
            {
                return new CellCross(cell, RejectionReason.Crossed, null, IsChecked: false);
            }

            if (_checked.TryGetValue(cell, out var rejected))
            {
                return rejected;
            }

            foreach (var reason in ReasonOrder)
            {
                if (FindBlocker(cell, reason, cats) is { } blocker)
                {
                    return new CellCross(cell, reason, blocker, IsChecked: false);
                }
            }

            return null;
        }

        /// <summary>
        /// The cat that rules <paramref name="cell"/> out for <paramref name="reason"/>, or null if none does.
        /// </summary>
        public CellPosition? FindBlocker(CellPosition cell, RejectionReason reason, IEnumerable<CellPosition> cats)
        {
            ArgumentNullException.ThrowIfNull(cats);

            foreach (var cat in cats)
            {
                if (cat != cell && Blocks(cat, cell, reason))
                {
                    return cat;
                }
            }

            return null;
        }

        /// <summary>
        /// The cells a cat at <paramref name="blocker"/> controls for <paramref name="reason"/>: its row, column, region or neighbors.
        /// </summary>
        public IReadOnlySet<CellPosition> ZoneOf(CellPosition blocker, RejectionReason reason)
        {
            var zone = new HashSet<CellPosition>();
            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    var cell = new CellPosition(row, column);
                    if (Blocks(blocker, cell, reason))
                    {
                        zone.Add(cell);
                    }
                }
            }

            return zone;
        }

        /// <summary>
        /// Applies <paramref name="step"/>. <paramref name="cats"/> are the cats on the board before the step.
        /// </summary>
        public void Apply(SolverStepResponse step, IReadOnlyCollection<CellPosition> cats)
        {
            ArgumentNullException.ThrowIfNull(step);
            ArgumentNullException.ThrowIfNull(cats);

            var cell = new CellPosition(step.Row, step.Column);
            _undo.Push(step.Kind switch
            {
                SolverStepKind.Rejected => Reject(cell, step.Reason, cats),
                SolverStepKind.Backtracked => ReleaseCellsBlockedBy(cell),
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
        /// Forgets every rejected cell.
        /// </summary>
        public void Reset()
        {
            _checked.Clear();
            _undo.Clear();
        }

        private Action? Reject(CellPosition cell, RejectionReason? reason, IReadOnlyCollection<CellPosition> cats)
        {
            if (reason is not { } cause || cause == RejectionReason.Crossed || !Contains(cell))
            {
                return null;
            }

            var blocker = FindBlocker(cell, cause, cats);
            var hadPrevious = _checked.TryGetValue(cell, out var previous);
            _checked[cell] = new CellCross(cell, cause, blocker, IsChecked: true);

            return () =>
            {
                if (hadPrevious)
                {
                    _checked[cell] = previous!;
                }
                else
                {
                    _checked.Remove(cell);
                }
            };
        }

        private Action? ReleaseCellsBlockedBy(CellPosition cat)
        {
            var released = _checked.Values.Where(cross => cross.Blocker == cat).ToArray();
            if (released.Length == 0)
            {
                return null;
            }

            foreach (var cross in released)
            {
                _checked.Remove(cross.Cell);
            }

            return () =>
            {
                foreach (var cross in released)
                {
                    _checked[cross.Cell] = cross;
                }
            };
        }

        private bool Blocks(CellPosition cat, CellPosition cell, RejectionReason reason) => reason switch
        {
            RejectionReason.Row => cat.Row == cell.Row,
            RejectionReason.Column => cat.Column == cell.Column,
            RejectionReason.Region => Contains(cat) && Contains(cell) && RegionAt(cat) == RegionAt(cell),
            RejectionReason.Touching => cat != cell && Math.Abs(cat.Row - cell.Row) <= 1 && Math.Abs(cat.Column - cell.Column) <= 1,
            _ => false,
        };

        private bool Contains(CellPosition cell) =>
            cell.Row >= 0 && cell.Row < Size && cell.Column >= 0 && cell.Column < Size;
    }
}
