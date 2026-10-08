using System.Security.Cryptography;
using System.Text;
using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// SHA-256 hash of a solver algorithm, a board layout and optionally its placed marks, used to find already solved puzzles.
    /// Region ids are renumbered by first appearance so the same layout always gives the same hash,
    /// regardless of which ids the colors were given. Each algorithm gets its own fingerprint.
    /// </summary>
    public readonly record struct BoardFingerprint
    {
        public const int Length = 64;
        private const string Version = "v2";

        private readonly string? _value;

        private BoardFingerprint(string value) => _value = value;

        public string Value => _value ?? string.Empty;

        public static BoardFingerprint Compute(Board board, SolverAlgorithm algorithm) =>
            Compute(board, PlacedMarks.None, algorithm);

        public static BoardFingerprint Compute(Board board, PlacedMarks marks, SolverAlgorithm algorithm)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(BuildCanonicalText(board, marks, algorithm)));
            return new BoardFingerprint(Convert.ToHexStringLower(bytes));
        }

        public static BoardFingerprint FromString(string value)
        {
            if (value is null
                || value.Length != Length
                || !value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            {
                throw new DomainException($"A fingerprint must be {Length} lowercase hexadecimal characters.");
            }

            return new BoardFingerprint(value);
        }

        internal static string BuildCanonicalText(Board board, PlacedMarks marks, SolverAlgorithm algorithm)
        {
            if (string.IsNullOrEmpty(algorithm.Value))
            {
                throw new DomainException("A solver algorithm is required to compute a fingerprint.");
            }

            var canonicalIds = new Dictionary<RegionId, int>();
            foreach (var region in board.Regions)
            {
                canonicalIds[region] = canonicalIds.Count;
            }

            var builder = new StringBuilder();
            builder.Append(Version).Append(';').Append(algorithm.Value).Append(';').Append(board.Size).Append(';');
            builder.AppendJoin(',', board.Cells().Select(p => canonicalIds[board.RegionAt(p)]));

            if (marks is { IsEmpty: false })
            {
                builder.Append(';');
                builder.AppendJoin('|', marks.Marks
                    .OrderBy(m => m.Key.Row)
                    .ThenBy(m => m.Key.Column)
                    .Select(m => $"{m.Key.Row},{m.Key.Column},{(m.Value == CellMark.Cat ? 'C' : 'X')}"));
            }

            return builder.ToString();
        }

        public override string ToString() => Value;
    }
}
