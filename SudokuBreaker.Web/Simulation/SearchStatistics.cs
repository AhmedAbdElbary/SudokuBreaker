using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Simulation
{
    /// <summary>
    /// How much work the solver has done so far.
    /// </summary>
    public readonly record struct SearchStatistics(int Placements, int Rejections, int Backtracks, int DeadEnds)
    {
        /// <summary>
        /// Running totals: element <c>i</c> holds the statistics after the first <c>i</c> steps.
        /// </summary>
        public static SearchStatistics[] RunningTotals(IReadOnlyList<SolverStepResponse> steps)
        {
            ArgumentNullException.ThrowIfNull(steps);

            var totals = new SearchStatistics[steps.Count + 1];
            var current = default(SearchStatistics);
            for (var i = 0; i < steps.Count; i++)
            {
                current = steps[i].Kind switch
                {
                    SolverStepKind.Placed => current with { Placements = current.Placements + 1 },
                    SolverStepKind.Rejected => current with { Rejections = current.Rejections + 1 },
                    SolverStepKind.Backtracked => current with { Backtracks = current.Backtracks + 1 },
                    SolverStepKind.DeadEnd => current with { DeadEnds = current.DeadEnds + 1 },
                    _ => current,
                };
                totals[i + 1] = current;
            }

            return totals;
        }
    }
}
