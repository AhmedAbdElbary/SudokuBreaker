using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;

namespace SudokuBreaker.Domain.Tests
{
    public class PuzzleTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        private static readonly SolverAlgorithm Algorithm = SolverAlgorithm.BacktrackingMrv;

        private readonly Board _board = TestBoards.FromLetters(TestBoards.Level337);
        private readonly Solution _solution;

        public PuzzleTests()
        {
            _solution = new BacktrackingMeowBreakerSolver().Solve(_board, PlacedMarks.None)!;
        }

        [Fact]
        public void Create_SetsCreatedStatusAndFingerprint()
        {
            var marks = TestBoards.Marks((7, 4, CellMark.Cat));

            var puzzle = Puzzle.Create(_board, marks, Algorithm, Now);

            Assert.NotEqual(Guid.Empty, puzzle.Id);
            Assert.Equal(PuzzleStatus.Created, puzzle.Status);
            Assert.Equal(BoardFingerprint.Compute(_board, marks, Algorithm), puzzle.Fingerprint);
            Assert.Equal(Now, puzzle.CreatedAt);
            Assert.Equal(Algorithm, puzzle.Algorithm);
            Assert.Null(puzzle.Solution);
        }

        [Fact]
        public void Create_WithoutAlgorithm_Throws()
        {
            Assert.Throws<DomainException>(() => Puzzle.Create(_board, PlacedMarks.None, default, Now));
        }

        [Fact]
        public void Create_WithConflictingMarks_Throws()
        {
            var marks = TestBoards.Marks((0, 0, CellMark.Cat), (0, 1, CellMark.Cat));

            Assert.Throws<InvalidPlacedMarksException>(() => Puzzle.Create(_board, marks, Algorithm, Now));
        }

        [Fact]
        public void MarkSolved_SetsSolutionAndTiming()
        {
            var puzzle = Puzzle.Create(_board, PlacedMarks.None, Algorithm, Now);

            puzzle.MarkSolved(_solution, TimeSpan.FromMilliseconds(3), Now.AddSeconds(1));

            Assert.Equal(PuzzleStatus.Solved, puzzle.Status);
            Assert.Equal(_solution.Cats, puzzle.Solution!.Cats);
            Assert.Equal(TimeSpan.FromMilliseconds(3), puzzle.SolveDuration);
            Assert.Equal(Now.AddSeconds(1), puzzle.SolvedAt);
        }

        [Fact]
        public void MarkSolved_Twice_Throws()
        {
            var puzzle = Puzzle.Create(_board, PlacedMarks.None, Algorithm, Now);
            puzzle.MarkSolved(_solution, TimeSpan.Zero, Now);

            Assert.Throws<DomainException>(() => puzzle.MarkSolved(_solution, TimeSpan.Zero, Now));
        }

        [Fact]
        public void MarkSolved_WithSolutionBreakingMarks_Throws()
        {
            var crossedCat = _solution.Cats[0];
            var puzzle = Puzzle.Create(_board, TestBoards.Marks((crossedCat.Row, crossedCat.Column, CellMark.Crossed)), Algorithm, Now);

            Assert.Throws<InvalidSolutionException>(() => puzzle.MarkSolved(_solution, TimeSpan.Zero, Now));
        }

        [Fact]
        public void MarkUnsolvable_SetsStatusWithoutSolution()
        {
            var puzzle = Puzzle.Create(_board, PlacedMarks.None, Algorithm, Now);

            puzzle.MarkUnsolvable(TimeSpan.FromMilliseconds(1), Now);

            Assert.Equal(PuzzleStatus.Unsolvable, puzzle.Status);
            Assert.Null(puzzle.Solution);
        }

        [Fact]
        public void SolutionCreate_WithTouchingCats_Throws()
        {
            var cats = _solution.Cats.ToArray();
            cats[1] = new CellPosition(cats[1].Row, cats[0].Column + 1);

            Assert.Throws<InvalidSolutionException>(() => Solution.Create(_board, cats));
        }
    }
}
