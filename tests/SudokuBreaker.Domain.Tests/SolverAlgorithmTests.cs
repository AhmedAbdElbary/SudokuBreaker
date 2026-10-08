using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Domain.Tests
{
    public class SolverAlgorithmTests
    {
        [Theory]
        [InlineData("backtracking-mrv")]
        [InlineData("dlx2")]
        public void From_ValidId_KeepsValue(string value)
        {
            Assert.Equal(value, SolverAlgorithm.From(value).Value);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("Row-By-Row")]
        [InlineData("row by row")]
        public void From_InvalidId_Throws(string value)
        {
            Assert.Throws<DomainException>(() => SolverAlgorithm.From(value));
        }

        [Fact]
        public void From_TooLong_Throws()
        {
            Assert.Throws<DomainException>(() => SolverAlgorithm.From(new string('a', SolverAlgorithm.MaxLength + 1)));
        }

        [Fact]
        public void Equality_IsByValue()
        {
            Assert.Equal(SolverAlgorithm.RowByRow, SolverAlgorithm.From("row-by-row"));
        }
    }
}
