using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;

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
    /// Real solver that counts how often it is called. Wraps the backtracking MRV solver unless another is given.
    /// </summary>
    internal sealed class CountingSolver : ITraceableMeowBreakerSolver
    {
        private readonly ITraceableMeowBreakerSolver _inner;
        private readonly bool? _isDeterministic;

        /// <param name="isDeterministic">Overrides the inner solver's value, e.g. to simulate a non-deterministic algorithm.</param>
        public CountingSolver(ITraceableMeowBreakerSolver? inner = null, bool? isDeterministic = null)
        {
            _inner = inner ?? new BacktrackingMeowBreakerSolver();
            _isDeterministic = isDeterministic;
        }

        public int Calls { get; private set; }

        public int TracedCalls { get; private set; }

        public SolverAlgorithm Algorithm => _inner.Algorithm;

        public string DisplayName => _inner.DisplayName;

        public bool IsDeterministic => _isDeterministic ?? _inner.IsDeterministic;

        public Solution? Solve(Board board, PlacedMarks marks, CancellationToken cancellationToken = default)
        {
            Calls++;
            return _inner.Solve(board, marks, cancellationToken);
        }

        public Solution? Solve(Board board, PlacedMarks marks, ISolverStepRecorder recorder, CancellationToken cancellationToken = default)
        {
            Calls++;
            TracedCalls++;
            return _inner.Solve(board, marks, recorder, cancellationToken);
        }

        /// <summary>
        /// Catalog with every given solver enabled; the first one is the default.
        /// </summary>
        public static SolverCatalog Catalog(params IMeowBreakerSolver[] solvers) =>
            new SolverCatalog(solvers, new SolverOptions());
    }

    internal static class Handlers
    {
        /// <summary>
        /// Solve handler backed by <paramref name="repository"/>; traces go to <paramref name="traceQueue"/> or are dropped.
        /// </summary>
        public static SolvePuzzleHandler Solve(
            FakePuzzleRepository repository,
            SolverCatalog solvers,
            TimeProvider timeProvider,
            ITraceWriteQueue? traceQueue = null) =>
            new SolvePuzzleHandler(
                repository,
                repository,
                solvers,
                new SolverTraceGenerator(),
                traceQueue ?? new FakeTraceWriteQueue(),
                timeProvider);
    }

    internal sealed class FakeTraceWriteQueue : ITraceWriteQueue
    {
        public List<SolverTrace> Enqueued { get; } = new List<SolverTrace>();

        public ValueTask EnqueueAsync(SolverTrace trace, CancellationToken cancellationToken = default)
        {
            Enqueued.Add(trace);
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class FakeSolverTraceRepository : ISolverTraceRepository
    {
        public Dictionary<Guid, SolverTrace> Stored { get; } = new Dictionary<Guid, SolverTrace>();

        public Task<SolverTrace?> GetByPuzzleIdAsync(Guid puzzleId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.GetValueOrDefault(puzzleId));

        public Task AddAsync(SolverTrace trace, CancellationToken cancellationToken = default)
        {
            Stored[trace.PuzzleId] = trace;
            return Task.CompletedTask;
        }
    }

    internal sealed class FixedTimeProvider : TimeProvider
    {
        public FixedTimeProvider(DateTimeOffset now) => Now = now;

        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
