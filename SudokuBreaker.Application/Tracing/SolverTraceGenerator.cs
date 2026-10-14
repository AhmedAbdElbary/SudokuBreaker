using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Services;

namespace SudokuBreaker.Application.Tracing
{
    /// <summary>
    /// Outcome of a traced solver run.
    /// </summary>
    public sealed record TracedSolveResult(Solution? Solution, SolverTrace Trace);

    /// <summary>
    /// Runs a traceable solver on a puzzle while recording up to <see cref="CappedSolverStepRecorder.DefaultCapacity"/> steps.
    /// </summary>
    public sealed class SolverTraceGenerator
    {
        public TracedSolveResult Solve(Puzzle puzzle, ITraceableMeowBreakerSolver solver, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(puzzle);
            ArgumentNullException.ThrowIfNull(solver);

            var recorder = new CappedSolverStepRecorder();
            var solution = solver.Solve(puzzle.Board, puzzle.Marks, recorder, cancellationToken);

            return new TracedSolveResult(solution, SolverTrace.FromRecorder(puzzle.Id, puzzle.Board, recorder));
        }
    }
}
