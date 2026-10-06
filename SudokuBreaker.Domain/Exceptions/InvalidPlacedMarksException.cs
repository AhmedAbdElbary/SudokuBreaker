using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Exceptions
{
    public sealed class InvalidPlacedMarksException : DomainException
    {
        public InvalidPlacedMarksException(string message, IEnumerable<CellPosition> conflictingCells)
            : base(message)
        {
            ConflictingCells = conflictingCells.Distinct().OrderBy(p => p.Row).ThenBy(p => p.Column).ToArray();
        }

        public IReadOnlyList<CellPosition> ConflictingCells { get; }
    }
}
