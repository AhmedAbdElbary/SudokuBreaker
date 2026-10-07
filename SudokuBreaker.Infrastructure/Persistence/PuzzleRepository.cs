using Microsoft.EntityFrameworkCore;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Infrastructure.Persistence
{
    public sealed class PuzzleRepository : IPuzzleRepository
    {
        private readonly SudokuBreakerDbContext _dbContext;

        public PuzzleRepository(SudokuBreakerDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<Puzzle?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            _dbContext.Puzzles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        public Task<Puzzle?> GetByFingerprintAsync(BoardFingerprint fingerprint, CancellationToken cancellationToken = default) =>
            _dbContext.Puzzles.FirstOrDefaultAsync(p => p.Fingerprint == fingerprint, cancellationToken);

        public async Task<IReadOnlyList<Puzzle>> GetRecentAsync(int count, CancellationToken cancellationToken = default) =>
            await _dbContext.Puzzles
                .AsNoTracking()
                .OrderByDescending(p => p.CreatedAt)
                .Take(count)
                .ToListAsync(cancellationToken);

        public async Task AddAsync(Puzzle puzzle, CancellationToken cancellationToken = default) =>
            await _dbContext.Puzzles.AddAsync(puzzle, cancellationToken);
    }
}
