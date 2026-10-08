namespace SudokuBreaker.Domain.Exceptions
{
    /// <summary>
    /// The requested algorithm does not exist or is not enabled.
    /// </summary>
    public sealed class UnsupportedSolverAlgorithmException : DomainException
    {
        public UnsupportedSolverAlgorithmException(string message) : base(message)
        {
        }
    }
}
