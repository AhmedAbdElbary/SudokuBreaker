using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Repositories;

namespace SudokuBreaker.Application.Puzzles.Queries
{
    public sealed record GetPuzzleTraceQuery(Guid PuzzleId);

    public sealed class GetPuzzleTraceHandler
    {
        private readonly IPuzzleRepository _puzzles;
        private readonly ISolverTraceRepository _traces;
        private readonly SolverCatalog _solvers;
        private readonly SolverTraceGenerator _traceGenerator;

        public GetPuzzleTraceHandler(
            IPuzzleRepository puzzles,
            ISolverTraceRepository traces,
            SolverCatalog solvers,
            SolverTraceGenerator traceGenerator)
        {
            _puzzles = puzzles;
            _traces = traces;
            _solvers = solvers;
            _traceGenerator = traceGenerator;
        }

        /// <summary>
        /// Returns the stored trace of a non-deterministic solver, otherwise regenerates it by re-running the solver.
        /// Regenerated traces are not stored.
        /// </summary>
        /// <returns>The trace, or null when no puzzle has this id.</returns>
        /// <exception cref="Domain.Exceptions.UnsupportedSolverAlgorithmException">The puzzle's algorithm cannot replay its steps.</exception>
        public async Task<SolverTraceDto?> HandleAsync(GetPuzzleTraceQuery query, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var puzzle = await _puzzles.GetByIdAsync(query.PuzzleId, cancellationToken);
            if (puzzle is null)
            {
                return null;
            }

            var solver = _solvers.ResolveTraceable(puzzle.Algorithm);
            if (!solver.IsDeterministic)
            {
                var stored = await _traces.GetByPuzzleIdAsync(puzzle.Id, cancellationToken);
                if (stored is not null)
                {
                    return SolverTraceMapper.ToDto(stored, isRegenerated: false);
                }
            }

            var regenerated = _traceGenerator.Solve(puzzle, solver, cancellationToken).Trace;
            return SolverTraceMapper.ToDto(regenerated, isRegenerated: !solver.IsDeterministic);
        }
    }
}
