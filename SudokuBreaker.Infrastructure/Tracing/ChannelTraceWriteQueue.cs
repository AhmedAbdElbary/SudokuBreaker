using System.Threading.Channels;
using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Infrastructure.Tracing
{
    /// <summary>
    /// In-memory bounded queue of traces waiting to be stored. When full, new traces are dropped;
    /// they are regenerated on demand.
    /// </summary>
    public sealed class ChannelTraceWriteQueue : ITraceWriteQueue
    {
        public const int DefaultCapacity = 64;

        private readonly Channel<SolverTrace> _channel;

        public ChannelTraceWriteQueue(int capacity = DefaultCapacity)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

            _channel = Channel.CreateBounded<SolverTrace>(new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropWrite,
                SingleReader = true,
            });
        }

        /// <summary>
        /// Reader consumed by <see cref="TraceWriterService"/>.
        /// </summary>
        public ChannelReader<SolverTrace> Reader => _channel.Reader;

        public ValueTask EnqueueAsync(SolverTrace trace, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(trace);
            cancellationToken.ThrowIfCancellationRequested();

            _channel.Writer.TryWrite(trace);
            return ValueTask.CompletedTask;
        }
    }
}
