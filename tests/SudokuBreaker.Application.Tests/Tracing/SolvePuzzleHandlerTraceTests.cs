using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Tests.Fakes;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using static SudokuBreaker.Application.Tests.TestBoards;

namespace SudokuBreaker.Application.Tests.Tracing
{
    public class SolvePuzzleHandlerTraceTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private readonly FakePuzzleRepository _repository = new FakePuzzleRepository();
        private readonly FakeTraceWriteQueue _queue = new FakeTraceWriteQueue();
        private readonly FixedTimeProvider _time = new FixedTimeProvider(Now);

        [Fact]
        public async Task HandleAsync_DeterministicSolver_DoesNotRecordOrEnqueueTrace()
        {
            var solver = new CountingSolver();
            var handler = Handlers.Solve(_repository, CountingSolver.Catalog(solver), _time, _queue);

            await handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.Empty(_queue.Enqueued);
            Assert.Equal(0, solver.TracedCalls);
        }

        [Fact]
        public async Task HandleAsync_NonDeterministicSolver_SolvesOnceAndEnqueuesTraceOfSavedPuzzle()
        {
            var solver = new CountingSolver(isDeterministic: false);
            var handler = Handlers.Solve(_repository, CountingSolver.Catalog(solver), _time, _queue);

            var result = await handler.HandleAsync(new SolvePuzzleCommand(Level337));

            var trace = Assert.Single(_queue.Enqueued);
            Assert.Equal(result.Id, trace.PuzzleId);
            Assert.Equal(9, trace.BoardSize);
            Assert.Equal(SolverStepKind.Placed, trace.Steps[^1].Kind);
            Assert.Equal(1, solver.Calls);
            Assert.Equal(1, solver.TracedCalls);
            Assert.Equal("Solved", result.Status);
        }

        [Fact]
        public async Task HandleAsync_NonDeterministicFingerprintCacheHit_DoesNotEnqueueAgain()
        {
            var solver = new CountingSolver(isDeterministic: false);
            var handler = Handlers.Solve(_repository, CountingSolver.Catalog(solver), _time, _queue);

            await handler.HandleAsync(new SolvePuzzleCommand(Level337));
            var cached = await handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.True(cached.FromCache);
            Assert.Single(_queue.Enqueued);
        }

        [Fact]
        public async Task HandleAsync_NonDeterministicDuplicateSave_DoesNotEnqueueTrace()
        {
            var solver = new CountingSolver(isDeterministic: false);
            var handler = Handlers.Solve(_repository, CountingSolver.Catalog(solver), _time, _queue);
            _repository.ConcurrentlySavedPuzzle =
                Puzzle.Create(new Board(Level337), PlacedMarks.None, solver.Algorithm, Now);

            var result = await handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.True(result.FromCache);
            Assert.Empty(_queue.Enqueued);
        }
    }
}
