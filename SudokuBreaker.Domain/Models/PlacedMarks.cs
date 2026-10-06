using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Cats and crosses already placed on the board (for example detected in a screenshot).
    /// </summary>
    public sealed class PlacedMarks
    {
        private readonly Dictionary<CellPosition, CellMark> _marks;

        public PlacedMarks(IEnumerable<KeyValuePair<CellPosition, CellMark>> marks)
        {
            _marks = new Dictionary<CellPosition, CellMark>();
            foreach (var (position, mark) in marks ?? Enumerable.Empty<KeyValuePair<CellPosition, CellMark>>())
            {
                if (mark == CellMark.None)
                {
                    continue;
                }

                if (!Enum.IsDefined(mark))
                {
                    throw new InvalidPlacedMarksException($"Cell {position} has an unknown mark '{mark}'.", new[] { position });
                }

                if (_marks.TryGetValue(position, out var existing) && existing != mark)
                {
                    throw new InvalidPlacedMarksException($"Cell {position} cannot be both {existing} and {mark}.", new[] { position });
                }

                _marks[position] = mark;
            }
        }

        public static PlacedMarks None { get; } = new PlacedMarks(Enumerable.Empty<KeyValuePair<CellPosition, CellMark>>());

        public bool IsEmpty => _marks.Count == 0;

        public IReadOnlyDictionary<CellPosition, CellMark> Marks => _marks;

        public IEnumerable<CellPosition> Cats => _marks.Where(m => m.Value == CellMark.Cat).Select(m => m.Key);

        public IEnumerable<CellPosition> Crossed => _marks.Where(m => m.Value == CellMark.Crossed).Select(m => m.Key);

        public CellMark this[CellPosition position] =>
            _marks.TryGetValue(position, out var mark) ? mark : CellMark.None;

        /// <summary>
        /// Ensures all marks are on the board and the placed cats do not break the game rules.
        /// </summary>
        public void EnsureValidFor(Board board)
        {
            var outside = _marks.Keys.Where(p => !board.Contains(p)).ToList();
            if (outside.Count > 0)
            {
                throw new InvalidPlacedMarksException(
                    $"Marks are outside the {board.Size}x{board.Size} board: {string.Join(", ", outside)}.", outside);
            }

            var cats = Cats.ToList();
            var conflicts = new HashSet<CellPosition>();
            for (var i = 0; i < cats.Count; i++)
            {
                for (var j = i + 1; j < cats.Count; j++)
                {
                    var a = cats[i];
                    var b = cats[j];
                    if (a.Row == b.Row
                        || a.Column == b.Column
                        || board.RegionAt(a) == board.RegionAt(b)
                        || a.IsAdjacentTo(b))
                    {
                        conflicts.Add(a);
                        conflicts.Add(b);
                    }
                }
            }

            if (conflicts.Count > 0)
            {
                throw new InvalidPlacedMarksException(
                    $"Placed cats break the rules (same row, column, region or touching): {string.Join(", ", conflicts.OrderBy(p => p.Row).ThenBy(p => p.Column))}.",
                    conflicts);
            }
        }
    }
}
