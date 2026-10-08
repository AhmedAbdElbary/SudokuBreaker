namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// First rule a rejected cell broke. Solvers check the rules in the declared order.
    /// </summary>
    public enum RejectionReason
    {
        None = 0,

        /// <summary>
        /// The cell is crossed out by the placed marks.
        /// </summary>
        Crossed = 1,

        /// <summary>
        /// The row already has a cat.
        /// </summary>
        Row = 2,

        /// <summary>
        /// The column already has a cat.
        /// </summary>
        Column = 3,

        /// <summary>
        /// The region already has a cat.
        /// </summary>
        Region = 4,

        /// <summary>
        /// A cat touches the cell, diagonals included.
        /// </summary>
        Touching = 5,
    }
}
