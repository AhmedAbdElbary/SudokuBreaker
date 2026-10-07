using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Tests
{
    public class PlacedMarksTests
    {
        private readonly Board _board = TestBoards.FromLetters(TestBoards.Level337);

        [Fact]
        public void Create_SkipsNoneMarks()
        {
            var marks = TestBoards.Marks((0, 0, CellMark.None), (1, 1, CellMark.Crossed));

            Assert.Single(marks.Marks);
            Assert.Equal(CellMark.None, marks[new CellPosition(0, 0)]);
            Assert.Equal(CellMark.Crossed, marks[new CellPosition(1, 1)]);
        }

        [Fact]
        public void Create_WithCatAndCrossOnSameCell_Throws()
        {
            var exception = Assert.Throws<InvalidPlacedMarksException>(
                () => TestBoards.Marks((2, 3, CellMark.Cat), (2, 3, CellMark.Crossed)));

            Assert.Equal(new[] { new CellPosition(2, 3) }, exception.ConflictingCells);
        }

        [Fact]
        public void EnsureValidFor_WithTouchingCats_ReportsBothCells()
        {
            var marks = TestBoards.Marks((0, 0, CellMark.Cat), (1, 1, CellMark.Cat));

            var exception = Assert.Throws<InvalidPlacedMarksException>(() => marks.EnsureValidFor(_board));

            Assert.Equal(new[] { new CellPosition(0, 0), new CellPosition(1, 1) }, exception.ConflictingCells);
        }

        [Theory]
        [InlineData(0, 0, 0, 5)]
        [InlineData(0, 0, 5, 0)]
        [InlineData(0, 2, 2, 4)]
        public void EnsureValidFor_WithCatsSharingRowColumnOrRegion_Throws(int r1, int c1, int r2, int c2)
        {
            var marks = TestBoards.Marks((r1, c1, CellMark.Cat), (r2, c2, CellMark.Cat));

            Assert.Throws<InvalidPlacedMarksException>(() => marks.EnsureValidFor(_board));
        }

        [Fact]
        public void EnsureValidFor_WithMarkOutsideBoard_Throws()
        {
            var marks = TestBoards.Marks((9, 9, CellMark.Crossed));

            var exception = Assert.Throws<InvalidPlacedMarksException>(() => marks.EnsureValidFor(_board));

            Assert.Equal(new[] { new CellPosition(9, 9) }, exception.ConflictingCells);
        }

        [Fact]
        public void EnsureValidFor_WithValidMarks_DoesNotThrow()
        {
            var marks = TestBoards.Marks((7, 4, CellMark.Cat), (0, 0, CellMark.Crossed));

            marks.EnsureValidFor(_board);
        }
    }
}
