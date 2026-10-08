using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Infrastructure.Persistence;
using SudokuBreaker.Infrastructure.Tracing;

namespace SudokuBreaker.Infrastructure.Tests.Persistence
{
    public sealed class SolverTracePersistenceTests : IAsyncLifetime
    {
        private readonly SqliteConnection _connection = new SqliteConnection("Data Source=:memory:");
        private ServiceProvider _services = null!;

        public async Task InitializeAsync()
        {
            await _connection.OpenAsync();

            _services = new ServiceCollection()
                .AddDbContext<SudokuBreakerDbContext>(options => options.UseSqlite(_connection))
                .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SudokuBreakerDbContext>())
                .AddScoped<ISolverTraceRepository, SolverTraceRepository>()
                .AddScoped<IPuzzleRepository, PuzzleRepository>()
                .BuildServiceProvider();

            await using var scope = _services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SudokuBreakerDbContext>().Database.MigrateAsync();
        }

        public async Task DisposeAsync()
        {
            await _services.DisposeAsync();
            await _connection.DisposeAsync();
        }

        [Fact]
        public async Task A_stored_trace_round_trips_every_step_and_count()
        {
            var puzzle = await AddPuzzleAsync();
            var trace = SolverTrace.Create(puzzle.Id, 5, SampleSteps(), totalSteps: 9);

            await StoreAsync(trace);
            var loaded = await LoadAsync(puzzle.Id);

            Assert.NotNull(loaded);
            Assert.Equal(5, loaded.BoardSize);
            Assert.Equal(9, loaded.TotalSteps);
            Assert.True(loaded.IsTruncated);
            Assert.Equal(trace.Steps, loaded.Steps);
        }

        [Fact]
        public async Task A_missing_trace_loads_as_null()
        {
            var puzzle = await AddPuzzleAsync();

            Assert.Null(await LoadAsync(puzzle.Id));
        }

        [Fact]
        public async Task The_writer_stores_a_queued_trace_once()
        {
            var puzzle = await AddPuzzleAsync();
            var writer = CreateWriter(new ChannelTraceWriteQueue());
            var trace = SolverTrace.Create(puzzle.Id, 5, SampleSteps(), totalSteps: 6);

            await writer.WriteAsync(trace);
            await writer.WriteAsync(SolverTrace.Create(puzzle.Id, 5, Array.Empty<SolverStep>(), totalSteps: 0));

            var loaded = await LoadAsync(puzzle.Id);
            Assert.NotNull(loaded);
            Assert.Equal(6, loaded.Steps.Count);
        }

        [Fact]
        public async Task The_writer_swallows_failures_for_a_trace_without_a_puzzle()
        {
            var writer = CreateWriter(new ChannelTraceWriteQueue());
            var orphan = SolverTrace.Create(Guid.NewGuid(), 5, SampleSteps(), totalSteps: 6);

            await writer.WriteAsync(orphan);

            Assert.Null(await LoadAsync(orphan.PuzzleId));
        }

        [Fact]
        public async Task The_background_service_drains_the_queue()
        {
            var puzzle = await AddPuzzleAsync();
            var queue = new ChannelTraceWriteQueue();
            var writer = CreateWriter(queue);

            await writer.StartAsync(CancellationToken.None);
            await queue.EnqueueAsync(SolverTrace.Create(puzzle.Id, 5, SampleSteps(), totalSteps: 6));

            SolverTrace? loaded = null;
            for (var attempt = 0; attempt < 100 && loaded is null; attempt++)
            {
                await Task.Delay(20);
                loaded = await LoadAsync(puzzle.Id);
            }

            await writer.StopAsync(CancellationToken.None);
            Assert.NotNull(loaded);
        }

        [Fact]
        public async Task A_full_queue_drops_new_traces_instead_of_blocking()
        {
            var queue = new ChannelTraceWriteQueue(capacity: 1);
            var first = SolverTrace.Create(Guid.NewGuid(), 5, SampleSteps(), totalSteps: 6);

            await queue.EnqueueAsync(first);
            await queue.EnqueueAsync(SolverTrace.Create(Guid.NewGuid(), 5, SampleSteps(), totalSteps: 6));

            Assert.True(queue.Reader.TryRead(out var read));
            Assert.Same(first, read);
            Assert.False(queue.Reader.TryRead(out _));
        }

        private TraceWriterService CreateWriter(ChannelTraceWriteQueue queue) =>
            new TraceWriterService(queue, _services.GetRequiredService<IServiceScopeFactory>(), NullLogger<TraceWriterService>.Instance);

        private async Task<Puzzle> AddPuzzleAsync()
        {
            var board = new Board(new[]
            {
                new[] { 0, 0, 1, 1, 1 },
                new[] { 0, 2, 2, 1, 1 },
                new[] { 2, 2, 3, 3, 1 },
                new[] { 4, 2, 3, 3, 3 },
                new[] { 4, 4, 4, 4, 3 },
            });
            var puzzle = Puzzle.Create(
                board,
                new PlacedMarks(Array.Empty<KeyValuePair<CellPosition, CellMark>>()),
                SolverAlgorithm.BacktrackingMrv,
                DateTimeOffset.UnixEpoch.AddDays(Random.Shared.Next(1, 10_000)));

            await using var scope = _services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IPuzzleRepository>().AddAsync(puzzle);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            return puzzle;
        }

        private async Task StoreAsync(SolverTrace trace)
        {
            await using var scope = _services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISolverTraceRepository>().AddAsync(trace);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        private async Task<SolverTrace?> LoadAsync(Guid puzzleId)
        {
            await using var scope = _services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISolverTraceRepository>().GetByPuzzleIdAsync(puzzleId);
        }

        private static SolverStep[] SampleSteps() =>
            new[]
            {
                SolverStep.Given(new CellPosition(0, 0)),
                SolverStep.Candidate(new CellPosition(1, 2)),
                SolverStep.Rejected(new CellPosition(1, 1), RejectionReason.Touching),
                SolverStep.Placed(new CellPosition(1, 2)),
                SolverStep.Backtracked(new CellPosition(1, 2)),
                SolverStep.DeadEnd(new CellPosition(4, 4)),
            };
    }
}
