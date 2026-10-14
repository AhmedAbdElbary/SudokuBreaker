using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;

namespace SudokuBreaker.Domain.Tests
{
    public class BacktrackingMeowBreakerSolverTests
    {
        private readonly BacktrackingMeowBreakerSolver _solver = new BacktrackingMeowBreakerSolver();
        private readonly Board _level337 = TestBoards.FromLetters(TestBoards.Level337);

        [Fact]
        public void Solve_Level337_ReturnsSolutionFollowingAllRules()
        {
            var solution = _solver.Solve(_level337, PlacedMarks.None);

            Assert.NotNull(solution);
            TestBoards.AssertFollowsRules(_level337, solution.Cats);
        }

        [Fact]
        public void Solve_Level337_PlacesCatInSingleCellRegion()
        {
            var solution = _solver.Solve(_level337, PlacedMarks.None);

            Assert.NotNull(solution);
            Assert.True(solution.HasCatAt(new CellPosition(7, 4)));
        }

        [Fact]
        public void Solve_WithGivenCatsFromSolution_ReturnsSameSolution()
        {
            var expected = _solver.Solve(_level337, PlacedMarks.None)!;
            var givens = TestBoards.Marks(expected.Cats.Take(3).Select(c => (c.Row, c.Column, CellMark.Cat)).ToArray());

            var solution = _solver.Solve(_level337, givens);

            Assert.NotNull(solution);
            Assert.Equal(expected.Cats, solution.Cats);
        }

        [Fact]
        public void Solve_WithCrossedCells_NeverPlacesCatOnThem()
        {
            var crossed = TestBoards.Marks((0, 0, CellMark.Crossed), (8, 8, CellMark.Crossed), (4, 5, CellMark.Crossed));

            var solution = _solver.Solve(_level337, crossed);

            if (solution is not null)
            {
                TestBoards.AssertFollowsRules(_level337, solution.Cats);
                Assert.All(crossed.Crossed, c => Assert.False(solution.HasCatAt(c)));
            }
        }

        [Fact]
        public void Solve_WithOnlyCellOfRegionCrossed_ReturnsNull()
        {
            var marks = TestBoards.Marks((7, 4, CellMark.Crossed));

            Assert.Null(_solver.Solve(_level337, marks));
        }

        [Fact]
        public void Solve_WithGivenCatOutsideAnySolution_ReturnsNull()
        {
            var marks = TestBoards.Marks((6, 4, CellMark.Cat));

            Assert.Null(_solver.Solve(_level337, marks));
        }

        [Fact]
        public void Solve_WithConflictingGivenCats_Throws()
        {
            var marks = TestBoards.Marks((0, 0, CellMark.Cat), (1, 1, CellMark.Cat));

            Assert.Throws<InvalidPlacedMarksException>(() => _solver.Solve(_level337, marks));
        }

        [Fact]
        public void Solve_UnsolvableBoard_ReturnsNull()
        {
            var board = TestBoards.FromLetters(TestBoards.Unsolvable5x5);

            Assert.Null(_solver.Solve(board, PlacedMarks.None));
        }

        [Fact]
        public void Solve_WhenCancelled_Throws()
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() => _solver.Solve(_level337, PlacedMarks.None, cancellation.Token));
        }
    }
}
