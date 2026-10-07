using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Domain.Services;

namespace SudokuBreaker.Application.Tests.Fakes
{
    internal sealed class FakePuzzleRepository : IPuzzleRepository, IUnitOfWork
    {
        private readonly List<Puzzle> _pending = new List<Puzzle>();

        public List<Puzzle> Saved { get; } = new List<Puzzle>();

        public int SaveChangesCalls { get; private set; }

        /// <summary>
        /// When set, the next save behaves as if another request stored this puzzle first.
        /// </summary>
        public Puzzle? ConcurrentlySavedPuzzle { get; set; }

        public Task<Puzzle?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Saved.FirstOrDefault(p => p.Id == id));

        public Task<Puzzle?> GetByFingerprintAsync(BoardFingerprint fingerprint, CancellationToken cancellationToken = default) =>
            Task.FromResult(Saved.FirstOrDefault(p => p.Fingerprint == fingerprint));

        public Task<IReadOnlyList<Puzzle>> GetRecentAsync(int count, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Puzzle>>(Saved.OrderByDescending(p => p.CreatedAt).Take(count).ToArray());

        public Task AddAsync(Puzzle puzzle, CancellationToken cancellationToken = default)
        {
            _pending.Add(puzzle);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            if (ConcurrentlySavedPuzzle is not null)
            {
                Saved.Add(ConcurrentlySavedPuzzle);
                ConcurrentlySavedPuzzle = null;
                _pending.Clear();
                throw new DuplicatePuzzleException("Duplicate fingerprint.");
            }

            Saved.AddRange(_pending);
            _pending.Clear();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Real solver that counts how often it is called.
    /// </summary>
    internal sealed class CountingSolver : IMeowDokuSolver
    {
        private readonly BacktrackingMeowDokuSolver _inner = new BacktrackingMeowDokuSolver();

        public int Calls { get; private set; }

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default)
        {
            Calls++;
            return _inner.Solve(board, marks, cancellationToken);
        }
    }

    internal sealed class FixedTimeProvider : TimeProvider
    {
        public FixedTimeProvider(DateTimeOffset now) => Now = now;

        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
