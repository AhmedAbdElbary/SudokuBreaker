using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models
{
    /// <summary>
    /// Immutable N x N layout of color regions. A valid board has exactly N distinct regions.
    /// </summary>
    public sealed class Board
    {
        public const int MinSize = 5;
        public const int MaxSize = 12;

        private readonly RegionId[,] _regions;

        public Board(IReadOnlyList<IReadOnlyList<int>> regions)
        {
            if (regions is null)
            {
                throw new InvalidBoardException("Board regions are required.");
            }

            var size = regions.Count;
            if (size < MinSize || size > MaxSize)
            {
                throw new InvalidBoardException($"Board size must be between {MinSize} and {MaxSize}, but was {size}.");
            }

            _regions = new RegionId[size, size];
            var distinctRegions = new List<RegionId>();

            for (var row = 0; row < size; row++)
            {
                var cells = regions[row];
                if (cells is null || cells.Count != size)
                {
                    throw new InvalidBoardException($"Row {row} must contain exactly {size} cells.");
                }

                for (var column = 0; column < size; column++)
                {
                    if (cells[column] < 0)
                    {
                        throw new InvalidBoardException($"Cell ({row},{column}) has a negative region id.");
                    }

                    var region = new RegionId(cells[column]);
                    _regions[row, column] = region;
                    if (!distinctRegions.Contains(region))
                    {
                        distinctRegions.Add(region);
                    }
                }
            }

            if (distinctRegions.Count != size)
            {
                throw new InvalidBoardException(
                    $"A {size}x{size} board must have exactly {size} regions, but {distinctRegions.Count} were found.");
            }

            Size = size;
            Regions = distinctRegions;
        }

        public int Size { get; }

        /// <summary>
        /// Distinct regions in order of first appearance (row by row).
        /// </summary>
        public IReadOnlyList<RegionId> Regions { get; }

        public RegionId RegionAt(int row, int column) => RegionAt(new CellPosition(row, column));

        public RegionId RegionAt(CellPosition position)
        {
            EnsureContains(position);
            return _regions[position.Row, position.Column];
        }

        public bool Contains(CellPosition position) => position.Row < Size && position.Column < Size;

        public IEnumerable<CellPosition> Cells()
        {
            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    yield return new CellPosition(row, column);
                }
            }
        }

        public int[][] ToArray()
        {
            var result = new int[Size][];
            for (var row = 0; row < Size; row++)
            {
                result[row] = new int[Size];
                for (var column = 0; column < Size; column++)
                {
                    result[row][column] = _regions[row, column].Value;
                }
            }

            return result;
        }

        private void EnsureContains(CellPosition position)
        {
            if (!Contains(position))
            {
                throw new DomainException($"Cell {position} is outside the {Size}x{Size} board.");
            }
        }
    }
}
