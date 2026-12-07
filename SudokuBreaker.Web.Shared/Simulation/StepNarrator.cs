using SudokuBreaker.Web.Api;
using SudokuBreaker.Web.Board;

namespace SudokuBreaker.Web.Simulation
{
    /// <summary>
    /// Plain-language explanations of solver steps and crosses.
    /// </summary>
    public static class StepNarrator
    {
        /// <summary>
        /// Short label of a cell, for example <c>R3C5</c> (1-based).
        /// </summary>
        public static string Label(CellPosition cell) => $"R{cell.Row + 1}C{cell.Column + 1}";

        /// <summary>
        /// Letter badge for a reason: R (row), C (column), G (region), T (touching), X (crossed out).
        /// </summary>
        public static string LetterOf(RejectionReason reason) => reason switch
        {
            RejectionReason.Row => "R",
            RejectionReason.Column => "C",
            RejectionReason.Region => "G",
            RejectionReason.Touching => "T",
            RejectionReason.Crossed => "X",
            _ => string.Empty,
        };

        /// <summary>
        /// Name of a reason for legends.
        /// </summary>
        public static string NameOf(RejectionReason reason) => reason switch
        {
            RejectionReason.Row => "Same row",
            RejectionReason.Column => "Same column",
            RejectionReason.Region => "Same region",
            RejectionReason.Touching => "Touching",
            RejectionReason.Crossed => "Crossed out on the puzzle",
            _ => "Allowed",
        };

        /// <summary>
        /// One sentence describing the current step. <paramref name="path"/> and <paramref name="map"/> describe the board after the step.
        /// </summary>
        public static string Describe(SolverStepResponse? step, SearchPath path, ExclusionMap map)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(map);

            if (step is null)
            {
                return "Ready. Press play to watch the solver place cats one by one.";
            }

            var cell = new CellPosition(step.Row, step.Column);
            var label = Label(cell);
            return step.Kind switch
            {
                SolverStepKind.Given => $"{label} holds a given cat. Its row, column, region and neighbors are crossed out.",
                SolverStepKind.Candidate => $"Trying {label}: no cat on the board rules it out.",
                SolverStepKind.Rejected => $"{label} rejected: {Because(cell, step.Reason, path, map, path.Cats)}.",
                SolverStepKind.Placed => $"Cat #{path.NumberOf(cell)} placed at {label}. Every cell it rules out gets a faint cross.",
                SolverStepKind.Backtracked => $"Backtrack: the cat at {label} led to a dead end, so it is removed and its crosses disappear.",
                SolverStepKind.DeadEnd => $"Dead end near {label}: every remaining cell is ruled out. The solver goes back to change an earlier cat.",
                _ => label,
            };
        }

        /// <summary>
        /// Tooltip for a crossed cell.
        /// </summary>
        public static string Tooltip(CellCross cross, SearchPath path, ExclusionMap map)
        {
            ArgumentNullException.ThrowIfNull(cross);
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(map);

            var prefix = cross.IsChecked ? "Checked by the solver and rejected" : "Ruled out";
            var cats = cross.Blocker is { } blocker ? new[] { blocker } : Array.Empty<CellPosition>();
            return $"{Label(cross.Cell)} · {prefix}: {Because(cross.Cell, cross.Reason, path, map, cats)}";
        }

        private static string Because(CellPosition cell, RejectionReason? reason, SearchPath path, ExclusionMap map, IReadOnlyCollection<CellPosition> cats)
        {
            if (reason is not { } cause)
            {
                return "it is not allowed";
            }

            if (cause == RejectionReason.Crossed)
            {
                return "the cell is crossed out on the puzzle";
            }

            var blocker = map.FindBlocker(cell, cause, cats);
            var cat = blocker is { } b ? $" ({CatName(b, path)})" : string.Empty;
            return cause switch
            {
                RejectionReason.Row => $"its row already has a cat{cat}",
                RejectionReason.Column => $"its column already has a cat{cat}",
                RejectionReason.Region => $"the {RegionPalette.NameOf(map.RegionAt(cell))} region already has a cat{cat}",
                RejectionReason.Touching => $"it touches a cat{cat}",
                _ => "it is not allowed",
            };
        }

        private static string CatName(CellPosition cat, SearchPath path) =>
            path.IsGiven(cat)
                ? $"given cat at {Label(cat)}"
                : path.NumberOf(cat) is int number
                    ? $"cat #{number} at {Label(cat)}"
                    : $"cat at {Label(cat)}";
    }
}
