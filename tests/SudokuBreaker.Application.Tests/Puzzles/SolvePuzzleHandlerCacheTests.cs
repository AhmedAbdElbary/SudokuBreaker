using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Tests.Fakes;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;
using static SudokuBreaker.Application.Tests.TestBoards;

namespace SudokuBreaker.Application.Tests.Puzzles
{
    public class SolvePuzzleHandlerCacheTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private readonly FakePuzzleRepository _repository = new FakePuzzleRepository();
        private readonly CountingSolver _solver = new CountingSolver();
        private readonly FixedTimeProvider _time = new FixedTimeProvider(Now);
        private readonly SolvePuzzleHandler _handler;

        public SolvePuzzleHandlerCacheTests()
        {
            _handler = new SolvePuzzleHandler(_repository, _repository, CountingSolver.Catalog(_solver), _time);
        }

        [Fact]
        public async Task HandleAsync_SameBoardTwice_ReturnsStoredPuzzleWithoutSolvingAgain()
        {
            var first = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));
            _time.Now = Now.AddMinutes(5);

            var second = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.True(second.FromCache);
            Assert.Equal(first.Id, second.Id);
            Assert.Equal(first.Cats, second.Cats);
            Assert.Equal(Now, second.CreatedAt);
            Assert.Equal(1, _solver.Calls);
            Assert.Single(_repository.Saved);
        }

        [Fact]
        public async Task HandleAsync_SameLayoutWithRenumberedColors_HitsCache()
        {
            var first = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            var second = await _handler.HandleAsync(new SolvePuzzleCommand(Renumbered(Level337)));

            Assert.True(second.FromCache);
            Assert.Equal(first.Id, second.Id);
            Assert.Equal(1, _solver.Calls);
        }

        [Fact]
        public async Task HandleAsync_SameUnsolvableBoardTwice_ReturnsStoredResult()
        {
            await _handler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));

            var second = await _handler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));

            Assert.True(second.FromCache);
            Assert.Equal("Unsolvable", second.Status);
            Assert.Equal(1, _solver.Calls);
        }

        [Fact]
        public async Task HandleAsync_MarksAgreeWithStoredLayoutSolution_ReusesItAndStoresMarkedPuzzle()
        {
            var layoutOnly = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));
            var cat = layoutOnly.Cats[0];
            var marks = new[] { new PlacedMarkDto(cat.Row, cat.Column, CellMarkDto.Cat) };

            var marked = await _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true));

            Assert.True(marked.FromCache);
            Assert.Equal("Solved", marked.Status);
            Assert.NotEqual(layoutOnly.Id, marked.Id);
            Assert.NotEqual(layoutOnly.Fingerprint, marked.Fingerprint);
            Assert.Equal(layoutOnly.Cats, marked.Cats);
            Assert.Equal(1, _solver.Calls);
            Assert.Equal(2, _repository.Saved.Count);
        }

        [Fact]
        public async Task HandleAsync_MarksDisagreeWithStoredLayoutSolution_SolvesAgain()
        {
            var layoutOnly = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));
            var cat = layoutOnly.Cats[0];
            var marks = new[] { new PlacedMarkDto(cat.Row, cat.Column, CellMarkDto.Crossed) };

            var marked = await _handler.HandleAsync(new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true));

            Assert.False(marked.FromCache);
            Assert.Equal(2, _solver.Calls);
            Assert.DoesNotContain(cat, marked.Cats);
        }

        [Fact]
        public async Task HandleAsync_StoredLayoutUnsolvable_MarkedPuzzleIsUnsolvableWithoutSolving()
        {
            await _handler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5));
            var marks = new[] { new PlacedMarkDto(4, 4, CellMarkDto.Crossed) };

            var marked = await _handler.HandleAsync(new SolvePuzzleCommand(Unsolvable5x5, marks, RespectPlacedMarks: true));

            Assert.True(marked.FromCache);
            Assert.Equal("Unsolvable", marked.Status);
            Assert.Equal(1, _solver.Calls);
        }

        [Fact]
        public async Task HandleAsync_ConcurrentSaveOfSameBoard_ReturnsStoredPuzzle()
        {
            var other = Puzzle.Create(new Board(Level337), PlacedMarks.None, SolverAlgorithm.BacktrackingMrv, Now.AddSeconds(-1));
            other.MarkSolved(new BacktrackingMeowDokuSolver().Solve(other.Board, PlacedMarks.None)!, TimeSpan.Zero, Now);
            _repository.ConcurrentlySavedPuzzle = other;

            var result = await _handler.HandleAsync(new SolvePuzzleCommand(Level337));

            Assert.True(result.FromCache);
            Assert.Equal(other.Id, result.Id);
            Assert.Single(_repository.Saved);
        }

        [Fact]
        public async Task HandleAsync_SameBoardWithDifferentAlgorithm_SolvesAndStoresSeparately()
        {
            var rowByRow = new CountingSolver(new RowByRowBacktrackingSolver());
            var handler = new SolvePuzzleHandler(_repository, _repository, CountingSolver.Catalog(_solver, rowByRow), _time);

            var first = await handler.HandleAsync(new SolvePuzzleCommand(Level337));
            var second = await handler.HandleAsync(new SolvePuzzleCommand(Level337, Algorithm: "row-by-row"));

            Assert.False(second.FromCache);
            Assert.Equal("backtracking-mrv", first.Algorithm);
            Assert.Equal("row-by-row", second.Algorithm);
            Assert.NotEqual(first.Fingerprint, second.Fingerprint);
            Assert.Equal(1, _solver.Calls);
            Assert.Equal(1, rowByRow.Calls);
            Assert.Equal(2, _repository.Saved.Count);
        }

        [Fact]
        public async Task HandleAsync_MarksWithOtherAlgorithmsLayoutStored_DoesNotReuseIt()
        {
            var rowByRow = new CountingSolver(new RowByRowBacktrackingSolver());
            var handler = new SolvePuzzleHandler(_repository, _repository, CountingSolver.Catalog(_solver, rowByRow), _time);
            var layoutOnly = await handler.HandleAsync(new SolvePuzzleCommand(Level337));
            var cat = layoutOnly.Cats[0];
            var marks = new[] { new PlacedMarkDto(cat.Row, cat.Column, CellMarkDto.Cat) };

            var marked = await handler.HandleAsync(
                new SolvePuzzleCommand(Level337, marks, RespectPlacedMarks: true, Algorithm: "row-by-row"));

            Assert.False(marked.FromCache);
            Assert.Equal(1, rowByRow.Calls);
        }
    }
}
