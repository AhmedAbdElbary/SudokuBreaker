using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Queries;
using SudokuBreaker.Application.Tests.Fakes;
using static SudokuBreaker.Application.Tests.TestBoards;

namespace SudokuBreaker.Application.Tests.Puzzles
{
    public class PuzzleQueryHandlerTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private readonly FakePuzzleRepository _repository = new FakePuzzleRepository();
        private readonly FixedTimeProvider _time = new FixedTimeProvider(Now);
        private readonly SolvePuzzleHandler _solveHandler;

        public PuzzleQueryHandlerTests()
        {
            _solveHandler = new SolvePuzzleHandler(_repository, _repository, CountingSolver.Catalog(new CountingSolver()), _time);
        }

        [Fact]
        public async Task GetById_ExistingPuzzle_ReturnsIt()
        {
            var solved = await _solveHandler.HandleAsync(new SolvePuzzleCommand(Level337));

            var result = await new GetPuzzleByIdHandler(_repository).HandleAsync(new GetPuzzleByIdQuery(solved.Id));

            Assert.NotNull(result);
            Assert.Equal(solved.Id, result.Id);
            Assert.Equal(solved.Cats, result.Cats);
            Assert.False(result.FromCache);
        }

        [Fact]
        public async Task GetById_UnknownId_ReturnsNull()
        {
            var result = await new GetPuzzleByIdHandler(_repository).HandleAsync(new GetPuzzleByIdQuery(Guid.NewGuid()));

            Assert.Null(result);
        }

        [Fact]
        public async Task GetHistory_ReturnsMostRecentFirst()
        {
            var older = await _solveHandler.HandleAsync(new SolvePuzzleCommand(Level337));
            _time.Now = Now.AddMinutes(1);
            var newer = await _solveHandler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));

            var history = await new GetPuzzleHistoryHandler(_repository).HandleAsync(new GetPuzzleHistoryQuery());

            Assert.Equal(new[] { newer.Id, older.Id }, history.Select(p => p.Id));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(1, 1)]
        [InlineData(500, 2)]
        public async Task GetHistory_ClampsCount(int requested, int expected)
        {
            await _solveHandler.HandleAsync(new SolvePuzzleCommand(Level337));
            await _solveHandler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));

            var history = await new GetPuzzleHistoryHandler(_repository).HandleAsync(new GetPuzzleHistoryQuery(requested));

            Assert.Equal(expected, history.Count);
        }
    }
}
