namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// Receives the steps of a solver run.
    /// </summary>
    public interface ISolverStepRecorder
    {
        /// <summary>
        /// False when steps are discarded, so solvers can skip the work of describing them.
        /// </summary>
        bool IsEnabled { get; }

        void Record(SolverStep step);
    }
}
