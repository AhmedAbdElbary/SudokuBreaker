using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Domain.Services;

namespace SudokuBreaker.Application.Puzzles.Commands
{
    public sealed class SolvePuzzleHandler
    {
        private readonly IPuzzleRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SolverCatalog _solvers;
        private readonly SolverTraceGenerator _traceGenerator;
        private readonly ITraceWriteQueue _traceQueue;
        private readonly TimeProvider _timeProvider;

        public SolvePuzzleHandler(
            IPuzzleRepository repository,
            IUnitOfWork unitOfWork,
            SolverCatalog solvers,
            SolverTraceGenerator traceGenerator,
            ITraceWriteQueue traceQueue,
            TimeProvider timeProvider)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _solvers = solvers;
            _traceGenerator = traceGenerator;
            _traceQueue = traceQueue;
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// Returns the stored result when the same board (and marks) was solved before by the same algorithm;
        /// otherwise solves and stores it.
        /// </summary>
        /// <exception cref="Domain.Exceptions.DomainException">The board, the marks or the algorithm are invalid.</exception>
        public async Task<PuzzleDto> HandleAsync(SolvePuzzleCommand command, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);

            var solver = _solvers.Resolve(command.Algorithm);
            var board = PuzzleMapper.ToBoard(command.Regions);
            var marks = command.RespectPlacedMarks ? PuzzleMapper.ToPlacedMarks(command.Marks) : PlacedMarks.None;
            var puzzle = Puzzle.Create(board, marks, solver.Algorithm, _timeProvider.GetUtcNow());

            var existing = await _repository.GetByFingerprintAsync(puzzle.Fingerprint, cancellationToken);
            if (existing is not null)
            {
                return PuzzleMapper.ToDto(existing, fromCache: true);
            }

            var fromCache = await TryCompleteFromLayoutOnlyPuzzleAsync(puzzle, cancellationToken);
            var trace = fromCache ? null : Solve(puzzle, solver, cancellationToken);

            try
            {
                await _repository.AddAsync(puzzle, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (DuplicatePuzzleException)
            {
                // Another request stored the same board in the meantime; return that one.
                var stored = await _repository.GetByFingerprintAsync(puzzle.Fingerprint, cancellationToken);
                if (stored is null)
                {
                    throw;
                }

                return PuzzleMapper.ToDto(stored, fromCache: true);
            }

            if (trace is not null)
            {
                await _traceQueue.EnqueueAsync(trace, cancellationToken);
            }

            return PuzzleMapper.ToDto(puzzle, fromCache);
        }

        /// <summary>
        /// When marks are given, reuses the stored result of the same board without marks (same algorithm) if it agrees with the marks.
        /// </summary>
        private async Task<bool> TryCompleteFromLayoutOnlyPuzzleAsync(Puzzle puzzle, CancellationToken cancellationToken)
        {
            if (puzzle.Marks.IsEmpty)
            {
                return false;
            }

            var layoutOnly = await _repository.GetByFingerprintAsync(
                BoardFingerprint.Compute(puzzle.Board, puzzle.Algorithm),
                cancellationToken);
            if (layoutOnly is null)
            {
                return false;
            }

            if (layoutOnly.Status == PuzzleStatus.Unsolvable)
            {
                puzzle.MarkUnsolvable(TimeSpan.Zero, _timeProvider.GetUtcNow());
                return true;
            }

            if (layoutOnly.Solution is not null && layoutOnly.Solution.IsConsistentWith(puzzle.Marks))
            {
                puzzle.MarkSolved(layoutOnly.Solution, TimeSpan.Zero, _timeProvider.GetUtcNow());
                return true;
            }

            return false;
        }

        /// <summary>
        /// Solves and completes <paramref name="puzzle"/>. Records the steps only for non-deterministic solvers,
        /// because deterministic ones can regenerate their trace on demand.
        /// </summary>
        /// <returns>The trace to store, or null when none is needed.</returns>
        private SolverTrace? Solve(Puzzle puzzle, IMeowBreakerSolver solver, CancellationToken cancellationToken)
        {
            Solution? solution;
            SolverTrace? trace = null;

            var started = _timeProvider.GetTimestamp();
            if (!solver.IsDeterministic && solver is ITraceableMeowBreakerSolver traceable)
            {
                var result = _traceGenerator.Solve(puzzle, traceable, cancellationToken);
                solution = result.Solution;
                trace = result.Trace;
            }
            else
            {
                solution = solver.Solve(puzzle.Board, puzzle.Marks, cancellationToken);
            }

            var duration = _timeProvider.GetElapsedTime(started);

            if (solution is null)
            {
                puzzle.MarkUnsolvable(duration, _timeProvider.GetUtcNow());
            }
            else
            {
                puzzle.MarkSolved(solution, duration, _timeProvider.GetUtcNow());
            }

            return trace;
        }
    }
}
