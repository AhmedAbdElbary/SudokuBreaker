using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Services
{
    /// <summary>
    /// Domain service that places one cat per row, column and region with no two cats touching.
    /// </summary>
    public interface IMeowDokuSolver
    {
        /// <summary>
        /// Returns a solution respecting <paramref name="marks"/>, or null when the puzzle has no solution.
        /// </summary>
        Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default);
    }
}
