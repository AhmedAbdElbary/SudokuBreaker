using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Domain.Repositories
{
    public interface ISolverTraceRepository
    {
        Task<SolverTrace?> GetByPuzzleIdAsync(Guid puzzleId, CancellationToken cancellationToken = default);

        Task AddAsync(SolverTrace trace, CancellationToken cancellationToken = default);
    }
}
