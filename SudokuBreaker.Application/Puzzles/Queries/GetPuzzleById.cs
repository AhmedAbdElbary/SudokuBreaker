using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Application.Puzzles.Queries
{
    public sealed record GetPuzzleByIdQuery(Guid Id);

    public sealed class GetPuzzleByIdHandler
    {
        private readonly IPuzzleRepository _repository;

        public GetPuzzleByIdHandler(IPuzzleRepository repository)
        {
            _repository = repository;
        }

        /// <returns>The puzzle, or null when no puzzle has this id.</returns>
        public async Task<PuzzleDto?> HandleAsync(GetPuzzleByIdQuery query, CancellationToken cancellationToken = default)
        {
            var puzzle = await _repository.GetByIdAsync(query.Id, cancellationToken);
            return puzzle is null ? null : PuzzleMapper.ToDto(puzzle, fromCache: false);
        }
    }
}
