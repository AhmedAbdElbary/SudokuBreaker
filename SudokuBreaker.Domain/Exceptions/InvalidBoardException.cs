namespace SudokuBreaker.Domain.Exceptions
{
    public sealed class InvalidBoardException : DomainException
    {
        public InvalidBoardException(string message) : base(message)
        {
        }
    }
}
