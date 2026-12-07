namespace SudokuBreaker.Web.Api
{
    /// <summary>
    /// Client abstraction for solving puzzles, analyzing screenshots, and reading history/traces.
    /// Implemented over HTTP in Blazor Server and in-browser in Blazor WebAssembly.
    /// </summary>
    public interface IPuzzleClient
    {
        /// <summary>
        /// Base address of the remote API, or null when running locally in the browser.
        /// </summary>
        Uri? BaseAddress { get; }

        /// <summary>
        /// Solves a puzzle or returns a validation problem.
        /// </summary>
        Task<SolveOutcome> SolveAsync(SolvePuzzleRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns a stored puzzle by identifier, or null when not found.
        /// </summary>
        Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns solver steps for replaying the search of puzzle <paramref name="id"/>, or null when not found.
        /// </summary>
        Task<TraceOutcome?> GetTraceAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists recent puzzles, newest first.
        /// </summary>
        Task<IReadOnlyList<PuzzleResponse>> GetHistoryAsync(int count = 20, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists enabled solver algorithms and the default algorithm identifier.
        /// </summary>
        Task<SolverAlgorithms> GetAlgorithmsAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Analyzes a screenshot and returns the detected board, marks, and warnings.
        /// </summary>
        Task<AnalyzeOutcome> AnalyzeAsync(
            Stream image,
            string fileName,
            string contentType,
            PixelRectangle? crop = null,
            CancellationToken cancellationToken = default);
    }
}
