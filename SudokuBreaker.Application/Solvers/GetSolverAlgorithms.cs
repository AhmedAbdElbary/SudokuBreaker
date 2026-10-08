using SudokuBreaker.Application.Puzzles.Dtos;

namespace SudokuBreaker.Application.Solvers
{
    public sealed record GetSolverAlgorithmsQuery;

    /// <summary>
    /// Lists the enabled solver algorithms and the default one.
    /// </summary>
    public sealed class GetSolverAlgorithmsHandler
    {
        private readonly SolverCatalog _catalog;

        public GetSolverAlgorithmsHandler(SolverCatalog catalog)
        {
            _catalog = catalog;
        }

        public SolverAlgorithmsDto Handle(GetSolverAlgorithmsQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            return new SolverAlgorithmsDto(
                _catalog.Default.Algorithm.Value,
                _catalog.Enabled.Select(s => new SolverAlgorithmDto(s.Algorithm.Value, s.DisplayName)).ToArray());
        }
    }
}
