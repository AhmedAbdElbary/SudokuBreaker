using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Aggregate root representing one MeowDoku puzzle and its solving outcome.
    /// </summary>
    public sealed class Puzzle
    {
        private Puzzle(Guid id, Board board, PlacedMarks marks, BoardFingerprint fingerprint, DateTimeOffset createdAt)
        {
            Id = id;
            Board = board;
            Marks = marks;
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

        public BoardFingerprint Fingerprint { get; }

        public PuzzleStatus Status { get; private set; }

        public Solution? Solution { get; private set; }

        public DateTimeOffset CreatedAt { get; }

        public DateTimeOffset? SolvedAt { get; private set; }

        public TimeSpan? SolveDuration { get; private set; }

        /// <param name="marks">Marks to respect; pass <see cref="PlacedMarks.None"/> to ignore existing marks.</param>
        public static Puzzle Create(Board board, PlacedMarks marks, DateTimeOffset createdAt)
        {
            if (board is null)
            {
                throw new InvalidBoardException("A board is required.");
            }

            marks ??= PlacedMarks.None;
            marks.EnsureValidFor(board);

            return new Puzzle(Guid.NewGuid(), board, marks, BoardFingerprint.Compute(board, marks), createdAt);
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
