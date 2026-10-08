using Microsoft.EntityFrameworkCore;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Infrastructure.Persistence
{
    public sealed class SolverTraceRepository : ISolverTraceRepository
    {
        private readonly SudokuBreakerDbContext _dbContext;

        public SolverTraceRepository(SudokuBreakerDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<SolverTrace?> GetByPuzzleIdAsync(Guid puzzleId, CancellationToken cancellationToken = default) =>
            _dbContext.SolverTraces.AsNoTracking().FirstOrDefaultAsync(t => t.PuzzleId == puzzleId, cancellationToken);

        public async Task AddAsync(SolverTrace trace, CancellationToken cancellationToken = default) =>
            await _dbContext.SolverTraces.AddAsync(trace, cancellationToken);
    }
}
