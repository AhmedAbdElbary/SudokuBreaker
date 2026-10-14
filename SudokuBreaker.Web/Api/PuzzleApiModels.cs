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

    /// <param name="Algorithm">Solver algorithm id; null uses the API default.</param>
    public sealed record SolvePuzzleRequest(
        int[][] Regions,
        IReadOnlyList<PlacedMark>? Marks,
        bool RespectPlacedMarks,
        string? Algorithm = null);

    public sealed record PuzzleResponse(
        Guid Id,
        string Fingerprint,
        string Status,
        string Algorithm,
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

    /// <param name="Id">Stable algorithm id sent in <see cref="SolvePuzzleRequest.Algorithm"/>.</param>
    /// <param name="DisplayName">Human-readable name.</param>
    public sealed record SolverAlgorithmOption(string Id, string DisplayName);

    /// <summary>
    /// Algorithms the API offers, and the one it uses when none is chosen.
    /// </summary>
    public sealed record SolverAlgorithms(string Default, IReadOnlyList<SolverAlgorithmOption> Algorithms)
    {
        /// <summary>
        /// Display name for <paramref name="id"/>, or the id itself when it is not offered (e.g. disabled later).
        /// </summary>
        public string DisplayNameOf(string id) =>
            Algorithms.FirstOrDefault(a => a.Id == id)?.DisplayName ?? id;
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
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string?>? RegionColors = null);

    /// <summary>
    /// Either a detected board layout or a problem describing why the screenshot was rejected.
    /// </summary>
    public sealed record AnalyzeOutcome(ScreenshotAnalysis? Analysis, ApiProblem? Problem)
    {
        public static AnalyzeOutcome Success(ScreenshotAnalysis analysis) => new(analysis, null);

        public static AnalyzeOutcome Failure(ApiProblem problem) => new(null, problem);
    }

    public enum SolverStepKind
    {
        Given,
        Candidate,
        Rejected,
        Placed,
        Backtracked,
        DeadEnd
    }

    public enum RejectionReason
    {
        Crossed,
        Row,
        Column,
        Region,
        Touching
    }

    /// <param name="Reason">Why the cell was rejected; null unless <paramref name="Kind"/> is <see cref="SolverStepKind.Rejected"/>.</param>
    public sealed record SolverStepResponse(SolverStepKind Kind, int Row, int Column, RejectionReason? Reason = null);

    /// <summary>
    /// Recorded solver steps for replaying the search of one puzzle.
    /// </summary>
    /// <param name="TotalSteps">Steps the solver made; larger than <paramref name="Steps"/> when truncated.</param>
    /// <param name="IsRegenerated">True when a stored trace was missing and the API ran the solver again.</param>
    public sealed record SolverTraceResponse(
        Guid PuzzleId,
        int Size,
        long TotalSteps,
        bool IsTruncated,
        bool IsRegenerated,
        IReadOnlyList<SolverStepResponse> Steps);

    /// <summary>
    /// Either a solver trace or a problem describing why it could not be produced.
    /// </summary>
    public sealed record TraceOutcome(SolverTraceResponse? Trace, ApiProblem? Problem)
    {
        public static TraceOutcome Success(SolverTraceResponse trace) => new(trace, null);

        public static TraceOutcome Failure(ApiProblem problem) => new(null, problem);
    }
}
