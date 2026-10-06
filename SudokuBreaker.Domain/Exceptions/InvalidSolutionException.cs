namespace SudokuBreaker.Domain.Exceptions
{
    public sealed class InvalidSolutionException : DomainException
    {
        public InvalidSolutionException(string message) : base(message)
        {
        }
    }
}
