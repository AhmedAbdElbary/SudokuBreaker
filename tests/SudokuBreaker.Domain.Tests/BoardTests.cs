using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Tests
{
    public class BoardTests
    {
        [Fact]
        public void Create_WithLevel337_HasNineRegions()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.Equal(9, board.Size);
            Assert.Equal(9, board.Regions.Count);
        }

        [Fact]
        public void Regions_AreOrderedByFirstAppearance()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.Equal("GPTVBLYOS".Select(c => new RegionId(c)), board.Regions);
        }

        [Theory]
        [InlineData(4)]
        [InlineData(13)]
        public void Create_WithSizeOutOfRange_Throws(int size)
        {
            var rows = Enumerable.Range(0, size)
                .Select(r => (IReadOnlyList<int>)Enumerable.Repeat(r, size).ToArray())
                .ToArray();

            Assert.Throws<InvalidBoardException>(() => new Board(rows));
        }

        [Fact]
        public void Create_WithNonSquareRow_Throws()
        {
            var rows = new[] { "ABCDE", "ABCDE", "ABCD", "ABCDE", "ABCDE" };

            Assert.Throws<InvalidBoardException>(() => TestBoards.FromLetters(rows));
        }

        [Fact]
        public void Create_WithWrongRegionCount_Throws()
        {
            var rows = new[] { "AAAAA", "BBBBB", "CCCCC", "DDDDD", "DDDDD" };

            var exception = Assert.Throws<InvalidBoardException>(() => TestBoards.FromLetters(rows));
            Assert.Contains("exactly 5 regions", exception.Message);
        }

        [Fact]
        public void Create_WithNegativeRegionId_Throws()
        {
            Assert.Throws<InvalidBoardException>(() => TestBoards.FromLetters(TestBoards.Level337, c => c == 'S' ? -1 : c));
        }

        [Fact]
        public void ToArray_ReturnsRegionIds()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            var array = board.ToArray();

            Assert.Equal('S', array[7][4]);
            Assert.Equal('O', array[8][8]);
        }

        [Fact]
        public void RegionAt_OutsideBoard_Throws()
        {
            var board = TestBoards.FromLetters(TestBoards.Level337);

            Assert.Throws<DomainException>(() => board.RegionAt(9, 0));
        }
    }
}
