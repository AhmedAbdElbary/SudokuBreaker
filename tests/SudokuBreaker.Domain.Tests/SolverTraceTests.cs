using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Domain.Tests
{
    public class SolverTraceTests
    {
        private static readonly Guid PuzzleId = Guid.NewGuid();

        [Fact]
        public void Create_ValidSteps_KeepsThemInOrder()
        {
            SolverStep[] steps = [SolverStep.Placed(new CellPosition(0, 1)), SolverStep.Backtracked(new CellPosition(0, 1))];

            var trace = SolverTrace.Create(PuzzleId, 5, steps, 2);

            Assert.Equal(PuzzleId, trace.PuzzleId);
            Assert.Equal(5, trace.BoardSize);
            Assert.Equal(steps, trace.Steps);
            Assert.False(trace.IsTruncated);
        }

        [Fact]
        public void Create_TotalAboveStepCount_IsTruncated()
        {
            var trace = SolverTrace.Create(PuzzleId, 5, [SolverStep.Placed(new CellPosition(0, 0))], 7);

            Assert.True(trace.IsTruncated);
            Assert.Equal(7, trace.TotalSteps);
        }

        [Fact]
        public void Create_EmptyPuzzleId_Throws()
        {
            Assert.Throws<DomainException>(() => SolverTrace.Create(Guid.Empty, 5, [], 0));
        }

        [Fact]
        public void Create_StepOutsideBoard_ThrowsWithCoordinates()
        {
            var exception = Assert.Throws<DomainException>(
                () => SolverTrace.Create(PuzzleId, 5, [SolverStep.Placed(new CellPosition(5, 0))], 1));

            Assert.Contains("(5,0)", exception.Message);
        }

        [Fact]
        public void Create_TotalBelowStepCount_Throws()
        {
            Assert.Throws<DomainException>(
                () => SolverTrace.Create(PuzzleId, 5, [SolverStep.Placed(new CellPosition(0, 0))], 0));
        }

        [Fact]
        public void Create_BoardSizeOutOfRange_Throws()
        {
            Assert.Throws<DomainException>(() => SolverTrace.Create(PuzzleId, 4, [], 0));
        }

        [Fact]
        public void FromRecorder_CopiesStepsAndTotal()
        {
            var recorder = new CappedSolverStepRecorder(capacity: 1);
            recorder.Record(SolverStep.Placed(new CellPosition(0, 0)));
            recorder.Record(SolverStep.Backtracked(new CellPosition(0, 0)));

            var trace = SolverTrace.FromRecorder(PuzzleId, TestBoards.FromLetters(TestBoards.Unsolvable5x5), recorder);

            Assert.Single(trace.Steps);
            Assert.Equal(2, trace.TotalSteps);
            Assert.True(trace.IsTruncated);
        }

        [Fact]
        public void SolverStep_RejectedWithoutReason_Throws()
        {
            Assert.Throws<DomainException>(
                () => new SolverStep(SolverStepKind.Rejected, new CellPosition(0, 0)));
        }

        [Fact]
        public void SolverStep_ReasonOnNonRejectedStep_Throws()
        {
            Assert.Throws<DomainException>(
                () => new SolverStep(SolverStepKind.Placed, new CellPosition(0, 0), RejectionReason.Row));
        }

        [Fact]
        public void SolverStep_UnknownKind_Throws()
        {
            Assert.Throws<DomainException>(() => new SolverStep((SolverStepKind)99, new CellPosition(0, 0)));
        }

        [Fact]
        public void CappedRecorder_NonPositiveCapacity_Throws()
        {
            Assert.Throws<DomainException>(() => new CappedSolverStepRecorder(0));
        }

        [Fact]
        public void CappedRecorder_BelowCapacity_IsNotTruncated()
        {
            var recorder = new CappedSolverStepRecorder(capacity: 2);
            recorder.Record(SolverStep.Candidate(new CellPosition(0, 0)));

            Assert.False(recorder.IsTruncated);
            Assert.Equal(1, recorder.TotalSteps);
        }

        [Fact]
        public void NullRecorder_IsDisabled()
        {
            Assert.False(NullSolverStepRecorder.Instance.IsEnabled);
        }
    }
}
