using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;

namespace SudokuBreaker.Domain.Tests
{
    /// <summary>
    /// Behavior every <see cref="ITraceableMeowBreakerSolver"/> must share. Add new traceable algorithms to <see cref="Solvers"/>.
    /// </summary>
    public class TraceableSolverContractTests
    {
        private readonly Board _level337 = TestBoards.FromLetters(TestBoards.Level337);

        public static TheoryData<string> Solvers => new TheoryData<string>
        {
            nameof(BacktrackingMeowBreakerSolver),
            nameof(RowByRowBacktrackingSolver),
        };

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithRecorder_ReturnsSameSolutionAsUntracedSolve(string solverName)
        {
            var solver = Create(solverName);

            var untraced = solver.Solve(_level337, PlacedMarks.None)!;
            var traced = solver.Solve(_level337, PlacedMarks.None, new CappedSolverStepRecorder())!;

            Assert.Equal(untraced.Cats, traced.Cats);
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_Level337_ReplayingStepsEndsOnSolution(string solverName)
        {
            var recorder = new CappedSolverStepRecorder();

            var solution = Create(solverName).Solve(_level337, PlacedMarks.None, recorder)!;

            Assert.False(recorder.IsTruncated);
            Assert.Equal(solution.Cats.OrderBy(c => c.Row).ThenBy(c => c.Column), Replay(recorder.Steps));
            Assert.Equal(SolverStepKind.Placed, recorder.Steps[^1].Kind);
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_Level337_RecordsChecksAndBacktracks(string solverName)
        {
            var recorder = new CappedSolverStepRecorder();

            Create(solverName).Solve(_level337, PlacedMarks.None, recorder);

            Assert.Contains(recorder.Steps, s => s.Kind == SolverStepKind.Rejected);
            Assert.Contains(recorder.Steps, s => s.Kind == SolverStepKind.Backtracked);
            Assert.All(
                recorder.Steps,
                s => Assert.Equal(s.Kind == SolverStepKind.Rejected, s.Reason != RejectionReason.None));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_UnsolvableBoard_EndsWithoutFullBoardAndRecordsDeadEnd(string solverName)
        {
            var board = TestBoards.FromLetters(TestBoards.Unsolvable5x5);
            var recorder = new CappedSolverStepRecorder();

            Assert.Null(Create(solverName).Solve(board, PlacedMarks.None, recorder));

            Assert.Contains(recorder.Steps, s => s.Kind == SolverStepKind.DeadEnd);
            Assert.Empty(Replay(recorder.Steps));
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithCrossedCell_RejectsItAsCrossed(string solverName)
        {
            var marks = TestBoards.Marks((0, 0, CellMark.Crossed));
            var recorder = new CappedSolverStepRecorder();

            Create(solverName).Solve(_level337, marks, recorder);

            Assert.Contains(SolverStep.Rejected(new CellPosition(0, 0), RejectionReason.Crossed), recorder.Steps);
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithSmallCapacity_TruncatesButStillSolves(string solverName)
        {
            var recorder = new CappedSolverStepRecorder(capacity: 10);

            var solution = Create(solverName).Solve(_level337, PlacedMarks.None, recorder);

            Assert.NotNull(solution);
            Assert.True(recorder.IsTruncated);
            Assert.Equal(10, recorder.Steps.Count);
            Assert.True(recorder.TotalSteps > 10);
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void IsDeterministic_SameInput_ProducesSameSteps(string solverName)
        {
            var solver = Create(solverName);
            var first = new CappedSolverStepRecorder();
            var second = new CappedSolverStepRecorder();

            solver.Solve(_level337, PlacedMarks.None, first);
            solver.Solve(_level337, PlacedMarks.None, second);

            Assert.True(solver.IsDeterministic);
            Assert.Equal(first.Steps, second.Steps);
        }

        [Fact]
        public void BacktrackingMrv_WithGivenCat_RecordsGivenStepFirst()
        {
            var recorder = new CappedSolverStepRecorder();
            var marks = TestBoards.Marks((7, 4, CellMark.Cat));

            new BacktrackingMeowBreakerSolver().Solve(_level337, marks, recorder);

            Assert.Equal(SolverStep.Given(new CellPosition(7, 4)), recorder.Steps[0]);
        }

        [Theory]
        [MemberData(nameof(Solvers))]
        public void Solve_WithNullRecorder_Throws(string solverName)
        {
            Assert.Throws<ArgumentNullException>(() => Create(solverName).Solve(_level337, PlacedMarks.None, null!));
        }

        /// <summary>
        /// Cats on the board after applying every step, ordered by row then column.
        /// </summary>
        private static IEnumerable<CellPosition> Replay(IEnumerable<SolverStep> steps)
        {
            var cats = new HashSet<CellPosition>();
            foreach (var step in steps)
            {
                switch (step.Kind)
                {
                    case SolverStepKind.Given:
                    case SolverStepKind.Placed:
                        Assert.True(cats.Add(step.Cell), $"Cat placed twice at {step.Cell}.");
                        break;
                    case SolverStepKind.Backtracked:
                        Assert.True(cats.Remove(step.Cell), $"Backtracked from empty cell {step.Cell}.");
                        break;
                }
            }

            return cats.OrderBy(c => c.Row).ThenBy(c => c.Column).ToArray();
        }

        private static ITraceableMeowBreakerSolver Create(string solverName) => solverName switch
        {
            nameof(BacktrackingMeowBreakerSolver) => new BacktrackingMeowBreakerSolver(),
            nameof(RowByRowBacktrackingSolver) => new RowByRowBacktrackingSolver(),
            _ => throw new ArgumentOutOfRangeException(nameof(solverName), solverName, null)
        };
    }
}
