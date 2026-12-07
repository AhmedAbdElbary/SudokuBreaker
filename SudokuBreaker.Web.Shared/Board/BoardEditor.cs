using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Board
{
    public enum EditorTool
    {
        Paint,
        Cat,
        Cross,
        Erase
    }

    /// <summary>
    /// UI state for a MeowBreaker board being entered by hand: colored regions, placed marks and the last solution.
    /// </summary>
    public sealed class BoardEditor
    {
        public const int MinSize = 5;
        public const int MaxSize = 12;
        public const int DefaultSize = 9;

        private int[,] _regions = new int[0, 0];
        private CellMark[,] _marks = new CellMark[0, 0];
        private readonly HashSet<CellPosition> _solutionCats = new();
        private readonly HashSet<CellPosition> _conflicts = new();
        private string?[]? _customColors;

        public BoardEditor(int size = DefaultSize)
        {
            Reset(size);
        }

        public int Size { get; private set; }

        public EditorTool Tool { get; set; } = EditorTool.Paint;

        public int SelectedRegion { get; set; }

        public bool RespectPlacedMarks { get; set; }

        /// <summary>
        /// Solver algorithm id to request; null lets the API use its default.
        /// </summary>
        public string? Algorithm { get; set; }

        public IReadOnlyCollection<CellPosition> SolutionCats => _solutionCats;

        public IReadOnlyCollection<CellPosition> Conflicts => _conflicts;

        public int RegionAt(int row, int column) => _regions[row, column];

        public CellMark MarkAt(int row, int column) => _marks[row, column];

        public bool IsSolutionCat(int row, int column) => _solutionCats.Contains(new CellPosition(row, column));

        public bool IsConflict(int row, int column) => _conflicts.Contains(new CellPosition(row, column));

        /// <summary>
        /// Increases every time a solution is shown so the UI can replay the reveal animation.
        /// </summary>
        public int SolutionVersion { get; private set; }

        public bool HasSolution => _solutionCats.Count > 0;

        public bool HasMarks => Marks().Any();

        /// <summary>
        /// Starts a new board where each row is its own region, which is always a structurally valid layout.
        /// </summary>
        public void Reset(int size)
        {
            if (size < MinSize || size > MaxSize)
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, $"Size must be between {MinSize} and {MaxSize}.");
            }

            Size = size;
            _customColors = null;
            _regions = new int[size, size];
            _marks = new CellMark[size, size];
            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                {
                    _regions[row, column] = row;
                }
            }

            SelectedRegion = 0;
            ClearResult();
        }

        /// <summary>
        /// CSS color of a region: the screenshot color when one was loaded, otherwise the palette color.
        /// </summary>
        public string ColorOf(int region) =>
            _customColors is { } colors && region >= 0 && region < colors.Length && colors[region] is { } color
                ? color
                : RegionPalette.CssColorOf(region);

        private static bool IsHexColor(string? value) =>
            value is { Length: 7 } && value[0] == '#' && value.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;

        /// <summary>
        /// Display name of a region; neutral when screenshot colors replace the named palette.
        /// </summary>
        public string NameOf(int region) =>
            _customColors is null ? RegionPalette.NameOf(region) : $"Region {region + 1}";

        public void Load(int[][] regions, IEnumerable<PlacedMark>? marks = null, IReadOnlyList<string?>? regionColors = null)
        {
            ArgumentNullException.ThrowIfNull(regions);
            var size = regions.Length;
            if (size < MinSize || size > MaxSize || regions.Any(row => row is null || row.Length != size))
            {
                throw new ArgumentException($"Regions must be a square matrix between {MinSize} and {MaxSize}.", nameof(regions));
            }

            Reset(size);

            // Region ids from the API can be any non-negative numbers; map them to palette indexes.
            var palette = new Dictionary<int, int>();
            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                {
                    var id = regions[row][column];
                    if (!palette.TryGetValue(id, out var index))
                    {
                        index = palette.Count % size;
                        palette[id] = index;
                    }

                    _regions[row, column] = index;
                }
            }

            if (regionColors is not null)
            {
                _customColors = new string?[size];
                foreach (var (id, index) in palette)
                {
                    if (id >= 0 && id < regionColors.Count && IsHexColor(regionColors[id]))
                    {
                        _customColors[index] ??= regionColors[id];
                    }
                }
            }

            foreach (var mark in marks ?? Enumerable.Empty<PlacedMark>())
            {
                if (Contains(mark.Row, mark.Column))
                {
                    _marks[mark.Row, mark.Column] = mark.Mark;
                }
            }
        }

        /// <summary>
        /// Applies the current tool to a cell. Returns true when the board changed.
        /// </summary>
        public bool Apply(int row, int column)
        {
            if (!Contains(row, column))
            {
                return false;
            }

            var changed = Tool switch
            {
                EditorTool.Paint => SetRegion(row, column, SelectedRegion),
                EditorTool.Cat => SetMark(row, column, _marks[row, column] == CellMark.Cat ? CellMark.None : CellMark.Cat),
                EditorTool.Cross => SetMark(row, column, _marks[row, column] == CellMark.Crossed ? CellMark.None : CellMark.Crossed),
                EditorTool.Erase => SetMark(row, column, CellMark.None),
                _ => false
            };

            if (changed)
            {
                ClearResult();
            }

            return changed;
        }

        /// <summary>
        /// Paints while dragging; marks are only toggled on click so a drag does not flip them repeatedly.
        /// </summary>
        public bool ApplyDrag(int row, int column) =>
            Tool is EditorTool.Paint or EditorTool.Erase && Apply(row, column);

        public void ClearMarks()
        {
            _marks = new CellMark[Size, Size];
            ClearResult();
        }

        public int CellCount(int region)
        {
            var count = 0;
            foreach (var value in _regions)
            {
                if (value == region)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Human readable problems that prevent solving, mirroring the domain board rules.
        /// </summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            var missing = Enumerable.Range(0, Size).Where(region => CellCount(region) == 0).ToList();
            if (missing.Count > 0)
            {
                errors.Add($"Every color must be used: {string.Join(", ", missing.Select(NameOf))} " +
                    $"{(missing.Count == 1 ? "has" : "have")} no cells.");
            }

            return errors;
        }

        public SolvePuzzleRequest ToRequest()
        {
            var regions = new int[Size][];
            for (var row = 0; row < Size; row++)
            {
                regions[row] = new int[Size];
                for (var column = 0; column < Size; column++)
                {
                    regions[row][column] = _regions[row, column];
                }
            }

            var marks = RespectPlacedMarks ? Marks().ToList() : null;
            var algorithm = string.IsNullOrWhiteSpace(Algorithm) ? null : Algorithm;
            return new SolvePuzzleRequest(regions, marks, RespectPlacedMarks, algorithm);
        }

        public void ShowSolution(PuzzleResponse puzzle)
        {
            ArgumentNullException.ThrowIfNull(puzzle);
            ClearResult();
            foreach (var cat in puzzle.Cats)
            {
                _solutionCats.Add(cat);
            }

            if (_solutionCats.Count > 0)
            {
                SolutionVersion++;
            }
        }

        public void ShowConflicts(IEnumerable<CellPosition>? cells)
        {
            ClearResult();
            foreach (var cell in cells ?? Enumerable.Empty<CellPosition>())
            {
                _conflicts.Add(cell);
            }
        }

        public void ClearResult()
        {
            _solutionCats.Clear();
            _conflicts.Clear();
        }

        private IEnumerable<PlacedMark> Marks()
        {
            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    if (_marks[row, column] != CellMark.None)
                    {
                        yield return new PlacedMark(row, column, _marks[row, column]);
                    }
                }
            }
        }

        private bool Contains(int row, int column) =>
            row >= 0 && row < Size && column >= 0 && column < Size;

        private bool SetRegion(int row, int column, int region)
        {
            if (region < 0 || region >= Size || _regions[row, column] == region)
            {
                return false;
            }

            _regions[row, column] = region;
            return true;
        }

        private bool SetMark(int row, int column, CellMark mark)
        {
            if (_marks[row, column] == mark)
            {
                return false;
            }

            _marks[row, column] = mark;
            return true;
        }
    }
}
