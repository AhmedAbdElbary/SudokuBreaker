using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Services
{
    /// <summary>
    /// Domain service that places one cat per row, column and region with no two cats touching.
    /// </summary>
    public interface IMeowBreakerSolver
    {
        /// <summary>
        /// Stable id of the algorithm, stored with each puzzle it solves.
        /// </summary>
        SolverAlgorithm Algorithm { get; }

        /// <summary>
        /// Human-readable algorithm name for the UI.
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// True when the same board and marks always produce the same search, so its trace can be regenerated instead of stored.
        /// </summary>
        bool IsDeterministic { get; }

        /// <summary>
        /// Returns a solution respecting <paramref name="marks"/>, or null when the puzzle has no solution.
        /// </summary>
        Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default);
    }
}
