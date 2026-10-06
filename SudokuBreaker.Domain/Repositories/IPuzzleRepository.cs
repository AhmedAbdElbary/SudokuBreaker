using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Repositories
{
    public interface IPuzzleRepository
    {
        Task<Puzzle?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

        Task<Puzzle?> GetByFingerprintAsync(BoardFingerprint fingerprint, CancellationToken cancellationToken = default);

        /// <summary>
        /// Most recently created puzzles first.
        /// </summary>
        Task<IReadOnlyList<Puzzle>> GetRecentAsync(int count, CancellationToken cancellationToken = default);

        Task AddAsync(Puzzle puzzle, CancellationToken cancellationToken = default);
    }
}
