using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;

namespace SudokuBreaker.Application.Tests.Solvers
{
    public class SolverCatalogTests
    {
        private readonly BacktrackingMeowBreakerSolver _mrv = new BacktrackingMeowBreakerSolver();
        private readonly RowByRowBacktrackingSolver _rowByRow = new RowByRowBacktrackingSolver();

        [Fact]
        public void Constructor_EmptyOptions_EnablesAllAndDefaultsToFirst()
        {
            var catalog = new SolverCatalog(Solvers(_mrv, _rowByRow), new SolverOptions());

            Assert.Same(_mrv, catalog.Default);
            Assert.Equal(new IMeowBreakerSolver[] { _mrv, _rowByRow }, catalog.Enabled);
        }

        [Fact]
        public void Constructor_Options_FiltersOrdersAndSetsDefault()
        {
            var options = new SolverOptions { Default = "row-by-row", Enabled = { "row-by-row" } };

            var catalog = new SolverCatalog(Solvers(_mrv, _rowByRow), options);

            Assert.Same(_rowByRow, catalog.Default);
            Assert.Same(_rowByRow, Assert.Single(catalog.Enabled));
        }

        [Fact]
        public void Constructor_UnknownEnabledAlgorithm_Throws()
        {
            var options = new SolverOptions { Enabled = { "quantum" } };

            Assert.Throws<InvalidOperationException>(() => new SolverCatalog(Solvers(_mrv), options));
        }

        [Fact]
        public void Constructor_DefaultNotEnabled_Throws()
        {
            var options = new SolverOptions { Default = "row-by-row", Enabled = { "backtracking-mrv" } };

            Assert.Throws<InvalidOperationException>(
                () => new SolverCatalog(Solvers(_mrv, _rowByRow), options));
        }

        [Fact]
        public void Constructor_DuplicateAlgorithm_Throws()
        {
            Assert.Throws<InvalidOperationException>(
                () => new SolverCatalog(Solvers(_mrv, new BacktrackingMeowBreakerSolver()), new SolverOptions()));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Resolve_NoAlgorithm_ReturnsDefault(string? algorithm)
        {
            var catalog = new SolverCatalog(Solvers(_mrv, _rowByRow), new SolverOptions());

            Assert.Same(_mrv, catalog.Resolve(algorithm));
        }

        [Fact]
        public void Resolve_EnabledAlgorithm_ReturnsIt()
        {
            var catalog = new SolverCatalog(Solvers(_mrv, _rowByRow), new SolverOptions());

            Assert.Same(_rowByRow, catalog.Resolve("row-by-row"));
        }

        [Fact]
        public void Resolve_DisabledAlgorithm_Throws()
        {
            var options = new SolverOptions { Enabled = { "backtracking-mrv" } };
            var catalog = new SolverCatalog(Solvers(_mrv, _rowByRow), options);

            Assert.Throws<UnsupportedSolverAlgorithmException>(() => catalog.Resolve("row-by-row"));
        }

        private static IMeowBreakerSolver[] Solvers(params IMeowBreakerSolver[] solvers) => solvers;
    }
}
