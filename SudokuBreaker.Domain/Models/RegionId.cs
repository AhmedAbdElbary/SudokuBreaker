using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Identifies a color region of the board.
    /// </summary>
    public readonly record struct RegionId
    {
        public RegionId(int value)
        {
            if (value < 0)
            {
                throw new DomainException($"Region id {value} cannot be negative.");
            }

            Value = value;
        }

        public int Value { get; }

        public override string ToString() => Value.ToString();
    }
}
