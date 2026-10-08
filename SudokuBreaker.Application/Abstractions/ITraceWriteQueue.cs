using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Application.Abstractions
{
    /// <summary>
    /// Stores solver traces in the background so solving never waits for them.
    /// </summary>
    public interface ITraceWriteQueue
    {
        /// <summary>
        /// Queues <paramref name="trace"/> for storage. Queued traces may be lost on shutdown; they can be regenerated.
        /// </summary>
        ValueTask EnqueueAsync(SolverTrace trace, CancellationToken cancellationToken = default);
    }
}
