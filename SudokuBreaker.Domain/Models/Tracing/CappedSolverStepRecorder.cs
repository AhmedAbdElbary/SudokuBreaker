using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// Keeps the first <see cref="Capacity"/> steps and counts the rest.
    /// </summary>
    public sealed class CappedSolverStepRecorder : ISolverStepRecorder
    {
        public const int DefaultCapacity = 100_000;

        private readonly List<SolverStep> _steps = new List<SolverStep>();

        public CappedSolverStepRecorder(int capacity = DefaultCapacity)
        {
            if (capacity <= 0)
            {
                throw new DomainException($"A step recorder capacity must be positive, but was {capacity}.");
            }

            Capacity = capacity;
        }

        public int Capacity { get; }

        public bool IsEnabled => true;

        /// <summary>
        /// Kept steps, in the order they happened.
        /// </summary>
        public IReadOnlyList<SolverStep> Steps => _steps;

        /// <summary>
        /// Number of steps the solver reported, including the ones that were not kept.
        /// </summary>
        public long TotalSteps { get; private set; }

        public bool IsTruncated => TotalSteps > _steps.Count;

        public void Record(SolverStep step)
        {
            TotalSteps++;
            if (_steps.Count < Capacity)
            {
                _steps.Add(step);
            }
        }
    }
}
