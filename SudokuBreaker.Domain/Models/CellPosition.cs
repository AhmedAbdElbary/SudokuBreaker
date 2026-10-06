using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    public readonly record struct CellPosition
    {
        public CellPosition(int row, int column)
        {
            if (row < 0 || column < 0)
            {
                throw new DomainException($"Cell position ({row},{column}) cannot be negative.");
            }

            Row = row;
            Column = column;
        }

        public int Row { get; }

        public int Column { get; }

        /// <summary>
        /// True when the cells touch horizontally, vertically or diagonally.
        /// </summary>
        public bool IsAdjacentTo(CellPosition other) =>
            this != other
            && Math.Abs(Row - other.Row) <= 1
            && Math.Abs(Column - other.Column) <= 1;

        public override string ToString() => $"({Row},{Column})";
    }
}
