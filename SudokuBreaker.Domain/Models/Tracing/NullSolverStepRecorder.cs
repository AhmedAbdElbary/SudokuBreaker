namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// Recorder that discards every step; used for plain, untraced solves.
    /// </summary>
    public sealed class NullSolverStepRecorder : ISolverStepRecorder
    {
        private NullSolverStepRecorder()
        {
        }

        public static NullSolverStepRecorder Instance { get; } = new NullSolverStepRecorder();

        public bool IsEnabled => false;

        public void Record(SolverStep step)
        {
        }
    }
}
