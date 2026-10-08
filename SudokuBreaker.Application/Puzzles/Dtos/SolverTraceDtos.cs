namespace SudokuBreaker.Application.Puzzles.Dtos
{
    /// <param name="Kind">Given, Candidate, Rejected, Placed, Backtracked or DeadEnd.</param>
    /// <param name="Reason">Crossed, Row, Column, Region or Touching for rejected steps; otherwise null.</param>
    public sealed record SolverStepDto(string Kind, int Row, int Column, string? Reason);

    /// <summary>
    /// Recorded search of a solver, replayed by the simulation page.
    /// </summary>
    /// <param name="TotalSteps">Steps the solver made; larger than <paramref name="Steps"/> when truncated.</param>
    /// <param name="IsRegenerated">
    /// True when the solver is non-deterministic and its stored trace was missing, so the steps were
    /// regenerated and may not lead to the stored result.
    /// </param>
    public sealed record SolverTraceDto(
        Guid PuzzleId,
        int Size,
        long TotalSteps,
        bool IsTruncated,
        bool IsRegenerated,
        IReadOnlyList<SolverStepDto> Steps);
}
