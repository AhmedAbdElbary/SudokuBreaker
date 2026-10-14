using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Domain.Services
{
    /// <summary>
    /// Solver that can report every step of its search, so the search can be replayed.
    /// </summary>
    public interface ITraceableMeowBreakerSolver : IMeowBreakerSolver
    {
        /// <summary>
        /// Same result as <see cref="IMeowBreakerSolver.Solve"/>, reporting each step to <paramref name="recorder"/>.
        /// </summary>
        Solution? Solve(Board board, PlacedMarks marks, ISolverStepRecorder recorder, CancellationToken cancellationToken = default);
    }
}
