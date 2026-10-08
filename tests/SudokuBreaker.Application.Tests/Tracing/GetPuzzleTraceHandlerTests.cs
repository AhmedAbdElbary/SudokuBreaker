using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Puzzles.Queries;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tests.Fakes;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;
using static SudokuBreaker.Application.Tests.TestBoards;

namespace SudokuBreaker.Application.Tests.Tracing
{
    public class GetPuzzleTraceHandlerTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private readonly FakePuzzleRepository _repository = new FakePuzzleRepository();
        private readonly FakeSolverTraceRepository _traces = new FakeSolverTraceRepository();
        private readonly FixedTimeProvider _time = new FixedTimeProvider(Now);

        [Fact]
        public async Task HandleAsync_UnknownPuzzle_ReturnsNull()
        {
            var handler = CreateHandler(CountingSolver.Catalog(new CountingSolver()));

            Assert.Null(await handler.HandleAsync(new GetPuzzleTraceQuery(Guid.NewGuid())));
        }

        [Fact]
        public async Task HandleAsync_DeterministicSolver_RegeneratesWithoutFlagOrStoring()
        {
            var catalog = CountingSolver.Catalog(new CountingSolver());
            var puzzle = await SolveAsync(catalog);

            var trace = await CreateHandler(catalog).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id));

            Assert.NotNull(trace);
            Assert.Equal(puzzle.Id, trace.PuzzleId);
            Assert.Equal(9, trace.Size);
            Assert.False(trace.IsRegenerated);
            Assert.False(trace.IsTruncated);
            Assert.Equal(trace.Steps.Count, trace.TotalSteps);
            Assert.Equal("Placed", trace.Steps[^1].Kind);
            Assert.Empty(_traces.Stored);
        }

        [Fact]
        public async Task HandleAsync_RejectedSteps_CarryReasonAsText()
        {
            var catalog = CountingSolver.Catalog(new CountingSolver());
            var puzzle = await SolveAsync(catalog);

            var trace = await CreateHandler(catalog).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id));

            var rejected = trace!.Steps.First(s => s.Kind == "Rejected");
            Assert.Contains(rejected.Reason, new[] { "Crossed", "Row", "Column", "Region", "Touching" });
            Assert.All(trace.Steps.Where(s => s.Kind != "Rejected"), s => Assert.Null(s.Reason));
        }

        [Fact]
        public async Task HandleAsync_NonDeterministicWithStoredTrace_ReturnsStoredTrace()
        {
            var solver = new CountingSolver(isDeterministic: false);
            var catalog = CountingSolver.Catalog(solver);
            var puzzle = await SolveAsync(catalog);
            _traces.Stored[puzzle.Id] = SolverTrace.Create(puzzle.Id, 9, [SolverStep.Placed(new CellPosition(2, 3))], 1);
            var tracedCallsBefore = solver.TracedCalls;

            var trace = await CreateHandler(catalog).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id));

            var step = Assert.Single(trace!.Steps);
            Assert.Equal(("Placed", 2, 3), (step.Kind, step.Row, step.Column));
            Assert.False(trace.IsRegenerated);
            Assert.Equal(tracedCallsBefore, solver.TracedCalls);
        }

        [Fact]
        public async Task HandleAsync_NonDeterministicWithoutStoredTrace_RegeneratesAndFlags()
        {
            var catalog = CountingSolver.Catalog(new CountingSolver(isDeterministic: false));
            var puzzle = await SolveAsync(catalog);

            var trace = await CreateHandler(catalog).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id));

            Assert.True(trace!.IsRegenerated);
            Assert.NotEmpty(trace.Steps);
            Assert.Empty(_traces.Stored);
        }

        [Fact]
        public async Task HandleAsync_AlgorithmRegisteredButDisabled_StillReplays()
        {
            var rowByRow = new CountingSolver(new RowByRowBacktrackingSolver());
            var solvers = new[] { new CountingSolver(), rowByRow };
            var puzzle = await SolveAsync(CountingSolver.Catalog(solvers), SolverAlgorithm.RowByRow.Value);
            var mrvOnly = new SolverCatalog(solvers, new SolverOptions { Enabled = { SolverAlgorithm.BacktrackingMrv.Value } });

            var trace = await CreateHandler(mrvOnly).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id));

            Assert.NotNull(trace);
            Assert.Equal(1, rowByRow.TracedCalls);
        }

        [Fact]
        public async Task HandleAsync_AlgorithmNotRegistered_Throws()
        {
            var rowByRow = new CountingSolver(new RowByRowBacktrackingSolver());
            var puzzle = await SolveAsync(CountingSolver.Catalog(rowByRow));

            await Assert.ThrowsAsync<UnsupportedSolverAlgorithmException>(
                () => CreateHandler(CountingSolver.Catalog(new CountingSolver())).HandleAsync(new GetPuzzleTraceQuery(puzzle.Id)));
        }

        private async Task<PuzzleDto> SolveAsync(SolverCatalog catalog, string? algorithm = null) =>
            await Handlers.Solve(_repository, catalog, _time)
                .HandleAsync(new SolvePuzzleCommand(Level337) { Algorithm = algorithm });

        private GetPuzzleTraceHandler CreateHandler(SolverCatalog catalog) =>
            new GetPuzzleTraceHandler(_repository, _traces, catalog, new SolverTraceGenerator());
    }
}
