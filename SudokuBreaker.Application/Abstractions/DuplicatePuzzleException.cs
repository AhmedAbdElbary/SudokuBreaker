namespace SudokuBreaker.Application.Abstractions
{
    /// <summary>
    /// Thrown by <see cref="IUnitOfWork.SaveChangesAsync"/> when a puzzle with the same fingerprint was saved concurrently.
    /// </summary>
    public sealed class DuplicatePuzzleException : Exception
    {
        public DuplicatePuzzleException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
