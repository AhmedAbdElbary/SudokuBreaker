using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Tests.Fakes;
using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using static SudokuBreaker.Application.Tests.TestBoards;

namespace SudokuBreaker.Application.Tests.Puzzles
{
    public class SolvePuzzleHandlerTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private readonly FakePuzzleRepository _repository = new FakePuzzleRepository();
        private readonly CountingSolver _solver = new CountingSolver();
        private readonly SolvePuzzleHandler _handler;

        public SolvePuzzleHandlerTests()
        {
            _handler = new SolvePuzzleHandler(_repository, _repository, CountingSolver.Catalog(_solver), new FixedTimeProvider(Now));
        }

        [Fact]
        public async Task HandleAsync_Level337_ReturnsSolvedPuzzle()
        {
            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.Equal("Solved", result.Status);
            Assert.Equal(9, result.Size);
            Assert.Equal(9, result.Cats.Count);
            Assert.Contains(new CellPositionDto(7, 4), result.Cats);
            Assert.Equal(Level337, result.Regions);
            Assert.Empty(result.Marks);
            Assert.False(result.FromCache);
            Assert.Equal(Now, result.CreatedAt);
            Assert.Equal(Now, result.SolvedAt);
            Assert.NotNull(result.SolveDurationMs);
        }

        [Fact]
        public async Task HandleAsync_SavesPuzzleOnce()
        {
            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            var saved = Assert.Single(_repository.Saved);
            Assert.Equal(result.Id, saved.Id);
            Assert.Equal(result.Fingerprint, saved.Fingerprint.Value);
            Assert.Equal(1, _repository.SaveChangesCalls);
            Assert.Equal(1, _solver.Calls);
        }

        [Fact]
        public async Task HandleAsync_RespectingMarks_KeepsMarksAndUsesThemInFingerprint()
        {
            var marks = new[]
            {
                new PlacedMarkDto(7, 4, CellMarkDto.Cat),
                new PlacedMarkDto(0, 0, CellMarkDto.Crossed),
            };

            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true));

            Assert.Equal("Solved", result.Status);
            Assert.Equal(new[] { new PlacedMarkDto(0, 0, CellMarkDto.Crossed), new PlacedMarkDto(7, 4, CellMarkDto.Cat) }, result.Marks);
            Assert.DoesNotContain(new CellPositionDto(0, 0), result.Cats);
            Assert.NotEqual(LayoutOnlyFingerprint(), result.Fingerprint);
        }

        [Fact]
        public async Task HandleAsync_IgnoringMarks_SolvesEmptyBoard()
        {
            var marks = new[] { new PlacedMarkDto(0, 0, CellMarkDto.Cat), new PlacedMarkDto(1, 1, CellMarkDto.Cat) };

            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: false));

            Assert.Equal("Solved", result.Status);
            Assert.Empty(result.Marks);
            Assert.Equal(LayoutOnlyFingerprint(), result.Fingerprint);
        }

        [Fact]
        public async Task HandleAsync_MarksWithNoSolution_ReturnsUnsolvable()
        {
            var marks = new[] { new PlacedMarkDto(7, 4, CellMarkDto.Crossed) };

            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true));

            Assert.Equal("Unsolvable", result.Status);
            Assert.Empty(result.Cats);
            Assert.Single(_repository.Saved);
        }

        [Fact]
        public async Task HandleAsync_UnsolvableBoard_ReturnsUnsolvableAndSaves()
        {
            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));

            Assert.Equal("Unsolvable", result.Status);
            Assert.Empty(result.Cats);
            Assert.Single(_repository.Saved);
        }

        [Fact]
        public async Task HandleAsync_ConflictingMarks_ThrowsAndSavesNothing()
        {
            var marks = new[] { new PlacedMarkDto(0, 0, CellMarkDto.Cat), new PlacedMarkDto(1, 1, CellMarkDto.Cat) };

            await Assert.ThrowsAsync<InvalidPlacedMarksException>(
                () => _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true)));

            Assert.Empty(_repository.Saved);
            Assert.Equal(0, _solver.Calls);
        }

        [Fact]
        public async Task HandleAsync_InvalidBoard_Throws()
        {
            var regions = new[] { new[] { 0, 1 }, new[] { 1, 0 } };

            await Assert.ThrowsAsync<InvalidBoardException>(() => _handler.HandleAsync(new SolvePuzzleCommand(regions)));

            Assert.Empty(_repository.Saved);
        }

        [Fact]
        public async Task HandleAsync_MissingRegions_Throws()
        {
            await Assert.ThrowsAsync<InvalidBoardException>(() => _handler.HandleAsync(new SolvePuzzleCommand(null!)));
        }

        [Fact]
        public async Task HandleAsync_NoAlgorithm_UsesDefaultAndReturnsIt()
        {
            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.Equal("backtracking-mrv", result.Algorithm);
            Assert.Equal(SolverAlgorithm.BacktrackingMrv, Assert.Single(_repository.Saved).Algorithm);
        }

        [Theory]
        [InlineData("row-by-row")]
        [InlineData("unknown")]
        [InlineData("Not Valid!")]
        public async Task HandleAsync_AlgorithmNotEnabled_ThrowsAndSavesNothing(string algorithm)
        {
            await Assert.ThrowsAsync<UnsupportedSolverAlgorithmException>(
                () => _handler.HandleAsync(new SolvePuzzleCommand(Level337, Algorithm: algorithm)));

            Assert.Empty(_repository.Saved);
            Assert.Equal(0, _solver.Calls);
        }

        private static string LayoutOnlyFingerprint() =>
            BoardFingerprint.Compute(new Board(Level337), SolverAlgorithm.BacktrackingMrv).Value;
    }
}
