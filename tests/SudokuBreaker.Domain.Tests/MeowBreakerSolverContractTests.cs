using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;

namespace SudokuBreaker.Domain.Tests
{
    /// <summary>
    /// Behavior every <see cref="IMeowBreakerSolver"/> must share. Add new algorithms to <see cref="Solvers"/>.
    /// </summary>
    public class MeowBreakerSolverContractTests
    {
        private readonly Board _level337 = TestBoards.FromLetters(TestBoards.Level337);

        public static TheoryData<string> Solvers => new TheoryData<string>
        {
            nameof(BacktrackingMeowBreakerSolver),
            nameof(RowByRowBacktrackingSolver),
        };

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_Level337_ReturnsSolutionFollowingAllRules(string solverName)
        {
            var solution = Create(solverName).Solve(_level337, PlacedMarks.None);

            Assert.NotNull(solution);
            TestBoards.AssertFollowsRules(_level337, solution.Cats);
            Assert.True(solution.HasCatAt(new CellPosition(7, 4)));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithGivenCats_KeepsThem(string solverName)
        {
            var solver = Create(solverName);
            var expected = solver.Solve(_level337, PlacedMarks.None)!;
            var givens = TestBoards.Marks(expected.Cats.Take(3).Select(c => (c.Row, c.Column, CellMark.Cat)).ToArray());

            var solution = solver.Solve(_level337, givens);

            Assert.NotNull(solution);
            Assert.True(solution.IsConsistentWith(givens));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithCrossedCells_NeverPlacesCatOnThem(string solverName)
        {
            var crossed = TestBoards.Marks((0, 0, CellMark.Crossed), (8, 8, CellMark.Crossed), (4, 5, CellMark.Crossed));

            var solution = Create(solverName).Solve(_level337, crossed);

            if (solution is not null)
            {
                TestBoards.AssertFollowsRules(_level337, solution.Cats);
                Assert.All(crossed.Crossed, c => Assert.False(solution.HasCatAt(c)));
            }
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithOnlyCellOfRegionCrossed_ReturnsNull(string solverName)
        {
            Assert.Null(Create(solverName).Solve(_level337, TestBoards.Marks((7, 4, CellMark.Crossed))));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_UnsolvableBoard_ReturnsNull(string solverName)
        {
            Assert.Null(Create(solverName).Solve(TestBoards.FromLetters(TestBoards.Unsolvable5x5), PlacedMarks.None));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithConflictingGivenCats_Throws(string solverName)
        {
            var marks = TestBoards.Marks((0, 0, CellMark.Cat), (1, 1, CellMark.Cat));

            Assert.Throws<InvalidPlacedMarksException>(() => Create(solverName).Solve(_level337, marks));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WhenCancelled_Throws(string solverName)
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(
                () => Create(solverName).Solve(_level337, PlacedMarks.None, cancellation.Token));
        }

        [Fact]
        public void Algorithms_AreDistinctAndNamed()
        {
            IMeowBreakerSolver[] solvers = [Create(nameof(BacktrackingMeowBreakerSolver)), Create(nameof(RowByRowBacktrackingSolver))];

            Assert.Equal(solvers.Length, solvers.Select(s => s.Algorithm).Distinct().Count());
            Assert.All(solvers, s => Assert.False(string.IsNullOrWhiteSpace(s.DisplayName)));
        }

        private static IMeowBreakerSolver Create(string solverName) => solverName switch
        {
            nameof(BacktrackingMeowBreakerSolver) => new BacktrackingMeowBreakerSolver(),
            nameof(RowByRowBacktrackingSolver) => new RowByRowBacktrackingSolver(),
            _ => throw new ArgumentOutOfRangeException(nameof(solverName), solverName, null)
        };
    }
}
