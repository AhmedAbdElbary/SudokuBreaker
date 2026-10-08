using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Stable identifier of a solving algorithm (lowercase letters, digits and dashes, e.g. "backtracking-mrv").
    /// Stored with each puzzle and part of its fingerprint, so results of different algorithms are cached separately.
    /// </summary>
    public readonly record struct SolverAlgorithm
    {
        public const int MaxLength = 64;

        private readonly string? _value;

        private SolverAlgorithm(string value) => _value = value;

        /// <summary>
        /// Depth-first backtracking that fills the most constrained region first.
        /// </summary>
        public static SolverAlgorithm BacktrackingMrv { get; } = new SolverAlgorithm("backtracking-mrv");

        /// <summary>
        /// Plain depth-first backtracking that places one cat per row, top to bottom.
        /// </summary>
        public static SolverAlgorithm RowByRow { get; } = new SolverAlgorithm("row-by-row");

        public string Value => _value ?? string.Empty;

        /// <exception cref="DomainException">The value is empty, too long or has characters other than a-z, 0-9 and '-'.</exception>
        public static SolverAlgorithm From(string value)
        {
            if (!TryFrom(value, out var algorithm))
            {
                throw new DomainException(
                    $"An algorithm id must be 1-{MaxLength} lowercase letters, digits or dashes, but was '{value}'.");
            }

            return algorithm;
        }

        public static bool TryFrom(string? value, out SolverAlgorithm algorithm)
        {
            if (string.IsNullOrEmpty(value)
                || value.Length > MaxLength
                || !value.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            {
                algorithm = default;
                return false;
            }

            algorithm = new SolverAlgorithm(value);
            return true;
        }

        public override string ToString() => Value;
    }
}
