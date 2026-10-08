using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Tests
{
    public class BoardFingerprintTests
    {
        private static readonly SolverAlgorithm Algorithm = SolverAlgorithm.BacktrackingMrv;

        [Fact]
        public void Compute_WithDifferentAlgorithm_ReturnsDifferentFingerprint()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.NotEqual(
                BoardFingerprint.Compute(board, SolverAlgorithm.BacktrackingMrv),
                BoardFingerprint.Compute(board, SolverAlgorithm.RowByRow));
        }

        [Fact]
        public void Compute_WithoutAlgorithm_Throws()
        {
            Assert.Throws<DomainException>(
                () => BoardFingerprint.Compute(TestBoards.FromLetters(TestBoards.Level337), default(SolverAlgorithm)));
        }

        [Fact]
        public void Compute_ReturnsLowercaseSha256Hex()
        {
            var fingerprint = BoardFingerprint.Compute(TestBoards.FromLetters(TestBoards.Level337), Algorithm);

            Assert.Equal(BoardFingerprint.Length, fingerprint.Value.Length);
            Assert.Matches("^[0-9a-f]{64}$", fingerprint.Value);
        }

        [Fact]
        public void Compute_WithRenumberedRegions_ReturnsSameFingerprint()
        {
            var original = TestBoards.FromLetters(TestBoards.Level337);
            var renumbered = TestBoards.FromLetters(TestBoards.Level337, c => 1000 - c);

            Assert.Equal(BoardFingerprint.Compute(original, Algorithm), BoardFingerprint.Compute(renumbered, Algorithm));
        }

        [Fact]
        public void Compute_WithDifferentLayout_ReturnsDifferentFingerprint()
        {
            var original = TestBoards.FromLetters(TestBoards.Level337);
            var changedRows = (string[])TestBoards.Level337.Clone();
            changedRows[0] = "GGPPPTTTT";
            var changed = TestBoards.FromLetters(changedRows);

            Assert.NotEqual(BoardFingerprint.Compute(original, Algorithm), BoardFingerprint.Compute(changed, Algorithm));
        }

        [Fact]
        public void Compute_WithMarks_DiffersFromLayoutOnly()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);
            var marks = TestBoards.Marks((7, 4, CellMark.Cat));

            Assert.NotEqual(BoardFingerprint.Compute(board, Algorithm), BoardFingerprint.Compute(board, marks, Algorithm));
        }

        [Fact]
        public void Compute_WithEmptyMarks_EqualsLayoutOnly()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.Equal(BoardFingerprint.Compute(board, Algorithm), BoardFingerprint.Compute(board, PlacedMarks.None, Algorithm));
        }

        [Fact]
        public void Compute_IgnoresMarkOrder()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);
            var first = TestBoards.Marks((7, 4, CellMark.Cat), (0, 0, CellMark.Crossed));
            var second = TestBoards.Marks((0, 0, CellMark.Crossed), (7, 4, CellMark.Cat));

            Assert.Equal(BoardFingerprint.Compute(board, first, Algorithm), BoardFingerprint.Compute(board, second, Algorithm));
        }

        [Fact]
        public void Compute_CatAndCrossOnSameCell_DiffersByMark()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.NotEqual(
                BoardFingerprint.Compute(board, TestBoards.Marks((0, 0, CellMark.Cat)), Algorithm),
                BoardFingerprint.Compute(board, TestBoards.Marks((0, 0, CellMark.Crossed)), Algorithm));
        }

        [Fact]
        public void FromString_RoundTripsComputedValue()
        {
            var fingerprint = BoardFingerprint.Compute(TestBoards.FromLetters(TestBoards.Level337), Algorithm);

            Assert.Equal(fingerprint, BoardFingerprint.FromString(fingerprint.Value));
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
        [InlineData("zzcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
        public void FromString_WithInvalidValue_Throws(string value)
        {
            Assert.Throws<DomainException>(() => BoardFingerprint.FromString(value));
        }
    }
}
