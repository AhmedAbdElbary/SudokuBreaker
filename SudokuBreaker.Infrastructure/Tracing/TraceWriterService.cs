using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Infrastructure.Tracing
{
    /// <summary>
    /// Stores queued solver traces, one database scope per trace.
    /// </summary>
    public sealed class TraceWriterService : BackgroundService
    {
        private readonly ChannelTraceWriteQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<TraceWriterService> _logger;

        public TraceWriterService(ChannelTraceWriteQueue queue, IServiceScopeFactory scopeFactory, ILogger<TraceWriterService> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var trace in _queue.Reader.ReadAllAsync(stoppingToken))
                {
                    await WriteAsync(trace, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        /// <summary>
        /// Stores one trace. Failures are logged, not thrown, because a missing trace is regenerated on demand.
        /// </summary>
        public async Task WriteAsync(SolverTrace trace, CancellationToken cancellationToken = default)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<ISolverTraceRepository>();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                if (await repository.GetByPuzzleIdAsync(trace.PuzzleId, cancellationToken) is not null)
                {
                    return;
                }

                await repository.AddAsync(trace, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Could not store the solver trace for puzzle {PuzzleId}.", trace.PuzzleId);
            }
        }
    }
}
