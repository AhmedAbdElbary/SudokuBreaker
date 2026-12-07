using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Wasm.Services
{
    /// <summary>
    /// Client-side persistence for solved puzzles in the standalone WebAssembly app.
    /// </summary>
    public interface IPuzzleStore
    {
        /// <summary>
        /// Returns all stored puzzles, newest first.
        /// </summary>
        Task<IReadOnlyList<PuzzleResponse>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Looks up a stored puzzle by identifier.
        /// </summary>
        Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Looks up a stored puzzle by canonical board fingerprint.
        /// </summary>
        Task<PuzzleResponse?> GetByFingerprintAsync(string fingerprint, CancellationToken cancellationToken = default);

        /// <summary>
        /// Saves a newly solved or unsolvable puzzle to the store.
        /// </summary>
        Task SaveAsync(PuzzleResponse puzzle, CancellationToken cancellationToken = default);
    }
}
