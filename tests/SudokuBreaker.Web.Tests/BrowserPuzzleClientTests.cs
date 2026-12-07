using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;
using SudokuBreaker.Wasm.Services;
using SudokuBreaker.Web.Api;
using WebCellMark = SudokuBreaker.Web.Api.CellMark;
using WebCellPosition = SudokuBreaker.Web.Api.CellPosition;
using WebPixelRectangle = SudokuBreaker.Application.Screenshots.PixelRectangle;

namespace SudokuBreaker.Web.Tests
{
    public sealed class BrowserPuzzleClientTests
    {
        private static readonly int[][] Solvable5x5 =
        {
            new[] { 0, 0, 1, 1, 1 },
            new[] { 0, 2, 2, 1, 3 },
            new[] { 0, 2, 4, 4, 3 },
            new[] { 0, 0, 4, 3, 3 },
            new[] { 0, 0, 0, 3, 3 }
        };

        private static readonly int[][] Unsolvable5x5 =
        {
            new[] { 0, 1, 2, 3, 4 },
            new[] { 0, 1, 2, 3, 4 },
            new[] { 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0, 0, 0 }
        };

        [Fact]
        public async Task Solve_valid_board_returns_solution_and_caches_repeats()
        {
            var client = CreateClient();
            var request = new SolvePuzzleRequest(Solvable5x5, null, RespectPlacedMarks: false);

            var first = await client.SolveAsync(request);
            var second = await client.SolveAsync(request);

            Assert.Null(first.Problem);
            Assert.NotNull(first.Puzzle);
            Assert.True(first.Puzzle.IsSolved);
            Assert.False(first.Puzzle.FromCache);
            Assert.Equal(5, first.Puzzle.Cats.Count);

            Assert.Null(second.Problem);
            Assert.NotNull(second.Puzzle);
            Assert.True(second.Puzzle.FromCache);
            Assert.Equal(first.Puzzle.Id, second.Puzzle.Id);
        }

        [Fact]
        public async Task Solve_unsolvable_board_returns_unsolvable_status()
        {
            var client = CreateClient();
            var request = new SolvePuzzleRequest(Unsolvable5x5, null, RespectPlacedMarks: false);

            var outcome = await client.SolveAsync(request);

            Assert.Null(outcome.Problem);
            Assert.NotNull(outcome.Puzzle);
            Assert.True(outcome.Puzzle.IsUnsolvable);
            Assert.Empty(outcome.Puzzle.Cats);
        }

        [Fact]
        public async Task Solve_conflicting_cats_returns_problem_with_conflicting_cells()
        {
            var client = CreateClient();
            var marks = new[]
            {
                new PlacedMark(0, 0, WebCellMark.Cat),
                new PlacedMark(0, 1, WebCellMark.Cat)
            };
            var request = new SolvePuzzleRequest(Solvable5x5, marks, RespectPlacedMarks: true);

            var outcome = await client.SolveAsync(request);

            Assert.Null(outcome.Puzzle);
            Assert.NotNull(outcome.Problem);
            Assert.Equal(400, outcome.Problem.Status);
            Assert.NotNull(outcome.Problem.ConflictingCells);
            Assert.Equal(2, outcome.Problem.ConflictingCells.Count);
        }

        [Fact]
        public async Task Solve_duplicate_conflicting_marks_on_same_cell_returns_problem_with_conflicting_cell()
        {
            var client = CreateClient();
            var marks = new[]
            {
                new PlacedMark(0, 0, WebCellMark.Cat),
                new PlacedMark(0, 0, WebCellMark.Crossed)
            };
            var request = new SolvePuzzleRequest(Solvable5x5, marks, RespectPlacedMarks: true);

            var outcome = await client.SolveAsync(request);

            Assert.Null(outcome.Puzzle);
            Assert.NotNull(outcome.Problem);
            Assert.Equal(400, outcome.Problem.Status);
            Assert.NotNull(outcome.Problem.ConflictingCells);
            var conflict = Assert.Single(outcome.Problem.ConflictingCells);
            Assert.Equal(new WebCellPosition(0, 0), conflict);
        }

        [Fact]
        public async Task GetTrace_returns_steps_for_stored_puzzle_and_null_for_missing()
        {
            var client = CreateClient();
            var missing = await client.GetTraceAsync(Guid.NewGuid());
            Assert.Null(missing);

            var solved = await client.SolveAsync(new SolvePuzzleRequest(Solvable5x5, null, RespectPlacedMarks: false));
            var traceOutcome = await client.GetTraceAsync(solved.Puzzle!.Id);

            Assert.NotNull(traceOutcome);
            Assert.Null(traceOutcome.Problem);
            Assert.NotNull(traceOutcome.Trace);
            Assert.Equal(solved.Puzzle.Id, traceOutcome.Trace.PuzzleId);
            Assert.Equal(5, traceOutcome.Trace.Size);
            Assert.NotEmpty(traceOutcome.Trace.Steps);
        }

        [Fact]
        public async Task GetAlgorithms_and_GetHistory_return_expected_results()
        {
            var client = CreateClient();

            var algorithms = await client.GetAlgorithmsAsync();
            Assert.Equal(SolverAlgorithm.BacktrackingMrv.Value, algorithms.Default);
            Assert.Equal(2, algorithms.Algorithms.Count);

            var solved = await client.SolveAsync(new SolvePuzzleRequest(Solvable5x5, null, RespectPlacedMarks: false));
            var history = await client.GetHistoryAsync(10);

            var entry = Assert.Single(history);
            Assert.Equal(solved.Puzzle!.Id, entry.Id);
        }

        private static BrowserPuzzleClient CreateClient()
        {
            IMeowBreakerSolver[] solvers =
            {
                new BacktrackingMeowBreakerSolver(),
                new RowByRowBacktrackingSolver()
            };
            var catalog = new SolverCatalog(solvers, new SolverOptions());
            var traceGenerator = new SolverTraceGenerator();
            var analyzeHandler = new AnalyzeScreenshotHandler(new StubGridRecognizer());
            return new BrowserPuzzleClient(catalog, traceGenerator, analyzeHandler, new InMemoryPuzzleStore(), TimeProvider.System);
        }

        private sealed class InMemoryPuzzleStore : IPuzzleStore
        {
            private readonly List<PuzzleResponse> _items = new();

            public Task<IReadOnlyList<PuzzleResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult<IReadOnlyList<PuzzleResponse>>(_items.ToArray());

            public Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
                Task.FromResult(_items.FirstOrDefault(p => p.Id == id));

            public Task<PuzzleResponse?> GetByFingerprintAsync(string fingerprint, CancellationToken cancellationToken = default) =>
                Task.FromResult(_items.FirstOrDefault(p => string.Equals(p.Fingerprint, fingerprint, StringComparison.Ordinal)));

            public Task SaveAsync(PuzzleResponse puzzle, CancellationToken cancellationToken = default)
            {
                _items.Insert(0, puzzle);
                return Task.CompletedTask;
            }
        }

        private sealed class StubGridRecognizer : IGridImageRecognizer
        {
            public Task<GridRecognition> RecognizeAsync(Stream image, WebPixelRectangle? crop = null, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }
    }
}
