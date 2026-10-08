namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// What a solver did at one step of its search.
    /// </summary>
    public enum SolverStepKind
    {
        /// <summary>
        /// A cat given by the placed marks was put on the board before the search.
        /// </summary>
        Given = 0,

        /// <summary>
        /// A cell passed every rule check and is a candidate for a cat.
        /// </summary>
        Candidate = 1,

        /// <summary>
        /// A cell failed a rule check; see <see cref="SolverStep.Reason"/>.
        /// </summary>
        Rejected = 2,

        /// <summary>
        /// A cat was placed on the cell.
        /// </summary>
        Placed = 3,

        /// <summary>
        /// The cat on the cell was removed because the search below it failed.
        /// </summary>
        Backtracked = 4,

        /// <summary>
        /// No cell is left for the row or region containing the cell, so the solver backtracks.
        /// </summary>
        DeadEnd = 5,
    }
}
