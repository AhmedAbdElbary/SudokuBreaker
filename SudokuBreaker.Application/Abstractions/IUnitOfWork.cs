namespace SudokuBreaker.Application.Abstractions
{
    /// <summary>
    /// Commits the changes tracked by repositories as one unit.
    /// </summary>
    public interface IUnitOfWork
    {
        /// <exception cref="DuplicatePuzzleException">A puzzle with the same fingerprint already exists.</exception>
        Task SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
