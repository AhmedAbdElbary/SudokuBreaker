using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Aggregate root representing one MeowBreaker puzzle and its solving outcome.
    /// </summary>
    public sealed class Puzzle
    {
        private Puzzle(
            Guid id,
            Board board,
            PlacedMarks marks,
            SolverAlgorithm algorithm,
            BoardFingerprint fingerprint,
            DateTimeOffset createdAt)
        {
            Id = id;
            Board = board;
            Marks = marks;
            Algorithm = algorithm;
            Fingerprint = fingerprint;
            CreatedAt = createdAt;
            Status = PuzzleStatus.Created;
        }

        public Guid Id { get; }

        public Board Board { get; }

        /// <summary>
        /// Marks the solver must respect. Empty when existing marks are ignored.
        /// </summary>
        public PlacedMarks Marks { get; }

        /// <summary>
        /// Algorithm used (or to be used) to solve this puzzle. Part of the fingerprint.
        /// </summary>
        public SolverAlgorithm Algorithm { get; }

        public BoardFingerprint Fingerprint { get; }

        public PuzzleStatus Status { get; private set; }

        public Solution? Solution { get; private set; }

        public DateTimeOffset CreatedAt { get; }

        public DateTimeOffset? SolvedAt { get; private set; }

        public TimeSpan? SolveDuration { get; private set; }

        /// <param name="marks">Marks to respect; pass <see cref="PlacedMarks.None"/> to ignore existing marks.</param>
        /// <param name="algorithm">Algorithm that solves this puzzle.</param>
        public static Puzzle Create(Board board, PlacedMarks marks, SolverAlgorithm algorithm, DateTimeOffset createdAt)
        {
            if (board is null)
            {
                throw new InvalidBoardException("A board is required.");
            }

            if (string.IsNullOrEmpty(algorithm.Value))
            {
                throw new DomainException("A solver algorithm is required.");
            }

            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            return new Puzzle(
                Guid.NewGuid(),
                board,
                marks,
                algorithm,
                BoardFingerprint.Compute(board, marks, algorithm),
                createdAt);
        }

        public void MarkSolved(Solution solution, TimeSpan duration, DateTimeOffset solvedAt)
        {
            EnsureNotFinished();

            if (solution is null)
            {
                throw new InvalidSolutionException("A solution is required.");
            }

            var validated = Solution.Create(Board, solution.Cats);
            if (!validated.IsConsistentWith(Marks))
            {
                throw new InvalidSolutionException("The solution does not respect the placed marks.");
            }

            Solution = validated;
            Complete(PuzzleStatus.Solved, duration, solvedAt);
        }

        public void MarkUnsolvable(TimeSpan duration, DateTimeOffset solvedAt)
        {
            EnsureNotFinished();
            Complete(PuzzleStatus.Unsolvable, duration, solvedAt);
        }

        private void Complete(PuzzleStatus status, TimeSpan duration, DateTimeOffset solvedAt)
        {
            Status = status;
            SolveDuration = duration;
            SolvedAt = solvedAt;
        }

        private void EnsureNotFinished()
        {
            if (Status != PuzzleStatus.Created)
            {
                throw new DomainException($"Puzzle {Id} is already {Status}.");
            }
        }
    }
}
