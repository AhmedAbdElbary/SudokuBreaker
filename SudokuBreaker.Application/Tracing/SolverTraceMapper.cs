using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Application.Tracing
{
    internal static class SolverTraceMapper
    {
        public static SolverTraceDto ToDto(SolverTrace trace, bool isRegenerated) =>
            new SolverTraceDto(
                trace.PuzzleId,
                trace.BoardSize,
                trace.TotalSteps,
                trace.IsTruncated,
                isRegenerated,
                trace.Steps.Select(ToDto).ToArray());

        private static SolverStepDto ToDto(SolverStep step) =>
            new SolverStepDto(
                step.Kind.ToString(),
                step.Cell.Row,
                step.Cell.Column,
                step.Reason == RejectionReason.None ? null : step.Reason.ToString());
    }
}
