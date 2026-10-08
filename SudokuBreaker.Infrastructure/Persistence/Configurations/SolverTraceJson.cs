using System.Text.Json;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Compact JSON shape for solver steps: one <c>[kind, row, column, reason]</c> array per step.
    /// </summary>
    internal static class SolverTraceJson
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        public static string FromSteps(IReadOnlyList<SolverStep> steps) =>
            JsonSerializer.Serialize(
                steps.Select(s => new[] { (int)s.Kind, s.Cell.Row, s.Cell.Column, (int)s.Reason }),
                Options);

        public static IReadOnlyList<SolverStep> ToSteps(string json) =>
            JsonSerializer.Deserialize<int[][]>(json, Options)!
                .Select(s => new SolverStep((SolverStepKind)s[0], new CellPosition(s[1], s[2]), (RejectionReason)s[3]))
                .ToArray();
    }
}
