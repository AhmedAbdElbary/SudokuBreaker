namespace SudokuBreaker.Web.Api
{
    public enum CellMark
    {
        None = 0,
        Cat = 1,
        Crossed = 2
    }

    public sealed record CellPosition(int Row, int Column);

    public sealed record PlacedMark(int Row, int Column, CellMark Mark);

    public sealed record SolvePuzzleRequest(
        int[][] Regions,
        IReadOnlyList<PlacedMark>? Marks,
        bool RespectPlacedMarks);

    public sealed record PuzzleResponse(
        Guid Id,
        string Fingerprint,
        string Status,
        int Size,
        int[][] Regions,
        IReadOnlyList<PlacedMark> Marks,
        IReadOnlyList<CellPosition> Cats,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SolvedAt,
        double? SolveDurationMs,
        bool FromCache)
    {
        public const string SolvedStatus = "Solved";
        public const string UnsolvableStatus = "Unsolvable";

        public bool IsSolved => Status == SolvedStatus;

        public bool IsUnsolvable => Status == UnsolvableStatus;
    }

    /// <summary>
    /// RFC 7807 problem returned by the API, including the domain extensions it adds.
    /// </summary>
    public sealed class ApiProblem
    {
        public string? Title { get; init; }

        public string? Detail { get; init; }

        public int? Status { get; init; }

        public IReadOnlyList<CellPosition>? ConflictingCells { get; init; }

        public Dictionary<string, string[]>? Errors { get; init; }

        public string Message
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(Title))
                {
                    parts.Add(Title);
                }

                if (!string.IsNullOrWhiteSpace(Detail))
                {
                    parts.Add(Detail);
                }

                if (Errors is not null)
                {
                    parts.AddRange(Errors.SelectMany(error => error.Value));
                }

                return parts.Count == 0 ? "The request failed." : string.Join(" ", parts);
            }
        }
    }

    /// <summary>
    /// Either a stored puzzle (solved or unsolvable) or a problem describing why the request was rejected.
    /// </summary>
    public sealed record SolveOutcome(PuzzleResponse? Puzzle, ApiProblem? Problem)
    {
        public static SolveOutcome Success(PuzzleResponse puzzle) => new(puzzle, null);

        public static SolveOutcome Failure(ApiProblem problem) => new(null, problem);
    }

    public sealed record PixelRectangle(int X, int Y, int Width, int Height);

    public sealed record ScreenshotAnalysis(
        int ImageWidth,
        int ImageHeight,
        PixelRectangle GridBounds,
        int Size,
        int[][] Regions,
        IReadOnlyList<PlacedMark> Marks,
        bool IsValidBoard,
        IReadOnlyList<string> Warnings);

    /// <summary>
    /// Either a detected board layout or a problem describing why the screenshot was rejected.
    /// </summary>
    public sealed record AnalyzeOutcome(ScreenshotAnalysis? Analysis, ApiProblem? Problem)
    {
        public static AnalyzeOutcome Success(ScreenshotAnalysis analysis) => new(analysis, null);

        public static AnalyzeOutcome Failure(ApiProblem problem) => new(null, problem);
    }
}
