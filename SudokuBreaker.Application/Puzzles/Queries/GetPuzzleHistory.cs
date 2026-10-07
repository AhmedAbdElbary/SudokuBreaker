using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Application.Puzzles.Queries
{
    /// <param name="Count">Number of puzzles to return, clamped between 1 and <see cref="GetPuzzleHistoryHandler.MaxCount"/>.</param>
    public sealed record GetPuzzleHistoryQuery(int Count = GetPuzzleHistoryHandler.DefaultCount);

    public sealed class GetPuzzleHistoryHandler
    {
        public const int DefaultCount = 20;
        public const int MaxCount = 100;

        private readonly IPuzzleRepository _repository;

        public GetPuzzleHistoryHandler(IPuzzleRepository repository)
        {
            _repository = repository;
        }

        /// <returns>Most recent puzzles first.</returns>
        public async Task<IReadOnlyList<PuzzleDto>> HandleAsync(GetPuzzleHistoryQuery query, CancellationToken cancellationToken = default)
        {
            var count = Math.Clamp(query.Count, 1, MaxCount);
            var puzzles = await _repository.GetRecentAsync(count, cancellationToken);
            return puzzles.Select(p => PuzzleMapper.ToDto(p, fromCache: false)).ToArray();
        }
    }
}
