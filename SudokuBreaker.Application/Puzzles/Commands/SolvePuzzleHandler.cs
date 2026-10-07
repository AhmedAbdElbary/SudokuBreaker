using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Domain.Services;

namespace SudokuBreaker.Application.Puzzles.Commands
{
    public sealed class SolvePuzzleHandler
    {
        private readonly IPuzzleRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMeowDokuSolver _solver;
        private readonly TimeProvider _timeProvider;

        public SolvePuzzleHandler(
            IPuzzleRepository repository,
            IUnitOfWork unitOfWork,
            IMeowDokuSolver solver,
            TimeProvider timeProvider)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _solver = solver;
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// Returns the stored result when the same board (and marks) was solved before; otherwise solves and stores it.
        /// </summary>
        /// <exception cref="Domain.Exceptions.DomainException">The board or the marks are invalid.</exception>
        public async Task<PuzzleDto> HandleAsync(SolvePuzzleCommand command, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);

            var board = PuzzleMapper.ToBoard(command.Regions);
            var marks = command.RespectPlacedMarks ? PuzzleMapper.ToPlacedMarks(command.Marks) : PlacedMarks.None;
            var puzzle = Puzzle.Create(board, marks, _timeProvider.GetUtcNow());

            var existing = await _repository.GetByFingerprintAsync(puzzle.Fingerprint, cancellationToken);
            if (existing is not null)
            {
                return PuzzleMapper.ToDto(existing, fromCache: true);
            }

            var fromCache = await TryCompleteFromLayoutOnlyPuzzleAsync(puzzle, cancellationToken);
            if (!fromCache)
            {
                Solve(puzzle, cancellationToken);
            }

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

            return PuzzleMapper.ToDto(puzzle, fromCache);
        }

        /// <summary>
        /// When marks are given, reuses the stored result of the same board without marks if it agrees with the marks.
        /// </summary>
        private async Task<bool> TryCompleteFromLayoutOnlyPuzzleAsync(Puzzle puzzle, CancellationToken cancellationToken)
        {
            if (puzzle.Marks.IsEmpty)
            {
                return false;
            }

            var layoutOnly = await _repository.GetByFingerprintAsync(BoardFingerprint.Compute(puzzle.Board), cancellationToken);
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

        private void Solve(Puzzle puzzle, CancellationToken cancellationToken)
        {
            var started = _timeProvider.GetTimestamp();
            var solution = _solver.Solve(puzzle.Board, puzzle.Marks, cancellationToken);
            var duration = _timeProvider.GetElapsedTime(started);

            if (solution is null)
            {
                puzzle.MarkUnsolvable(duration, _timeProvider.GetUtcNow());
            }
            else
            {
                puzzle.MarkSolved(solution, duration, _timeProvider.GetUtcNow());
            }
        }
    }
}
