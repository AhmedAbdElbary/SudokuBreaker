using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// Aggregate holding the recorded steps of one solver run for a puzzle, used to replay the search.
    /// </summary>
    public sealed class SolverTrace
    {
        private SolverTrace(Guid puzzleId, int boardSize, IReadOnlyList<SolverStep> steps, long totalSteps)
        {
            PuzzleId = puzzleId;
            BoardSize = boardSize;
            Steps = steps;
            TotalSteps = totalSteps;
        }

        public Guid PuzzleId { get; }

        public int BoardSize { get; }

        /// <summary>
        /// Recorded steps, in the order the solver made them.
        /// </summary>
        public IReadOnlyList<SolverStep> Steps { get; }

        /// <summary>
        /// Number of steps the solver made; larger than <see cref="Steps"/> when the trace was truncated.
        /// </summary>
        public long TotalSteps { get; }

        public bool IsTruncated => TotalSteps > Steps.Count;

        /// <exception cref="DomainException">The puzzle id is empty, the counts disagree or a step lies outside the board.</exception>
        public static SolverTrace Create(Guid puzzleId, int boardSize, IEnumerable<SolverStep> steps, long totalSteps)
        {
            if (puzzleId == Guid.Empty)
            {
                throw new DomainException("A solver trace requires a puzzle id.");
            }

            if (boardSize < Board.MinSize || boardSize > Board.MaxSize)
            {
                throw new DomainException(
                    $"A solver trace board size must be between {Board.MinSize} and {Board.MaxSize}, but was {boardSize}.");
            }

            var stepList = (steps ?? throw new DomainException("Solver trace steps are required.")).ToArray();
            if (totalSteps < stepList.Length)
            {
                throw new DomainException(
                    $"A solver trace cannot have more steps ({stepList.Length}) than its total ({totalSteps}).");
            }

            foreach (var step in stepList)
            {
                if (step.Cell.Row >= boardSize || step.Cell.Column >= boardSize)
                {
                    throw new DomainException($"Solver step {step.Kind} at {step.Cell} lies outside the {boardSize}x{boardSize} board.");
                }
            }

            return new SolverTrace(puzzleId, boardSize, stepList, totalSteps);
        }

        /// <summary>
        /// Builds a trace from the steps kept by <paramref name="recorder"/>.
        /// </summary>
        public static SolverTrace FromRecorder(Guid puzzleId, Board board, CappedSolverStepRecorder recorder)
        {
            ArgumentNullException.ThrowIfNull(board);
            ArgumentNullException.ThrowIfNull(recorder);

            return Create(puzzleId, board.Size, recorder.Steps, recorder.TotalSteps);
        }
    }
}
