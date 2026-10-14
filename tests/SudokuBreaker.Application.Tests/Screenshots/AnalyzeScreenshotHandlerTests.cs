using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Application.Tests.Screenshots
{
    public class AnalyzeScreenshotHandlerTests
    {
        [Fact]
        public async Task Passes_crop_and_maps_regions_and_marks()
        {
            var recognizer = new FakeRecognizer(new GridRecognition(
                800, 1200, new PixelRectangle(10, 20, 450, 450), TestBoards.Level337,
                new[] { new RecognizedMark(0, 1, CellMark.Cat), new RecognizedMark(4, 4, CellMark.Crossed) },
                new[] { "check colors" }));
            var handler = new AnalyzeScreenshotHandler(recognizer);

            var result = await handler.HandleAsync(new AnalyzeScreenshotCommand(Stream.Null, new PixelRectangleDto(10, 20, 450, 450)));

            Assert.Equal(new PixelRectangle(10, 20, 450, 450), recognizer.LastCrop);
            Assert.Equal(9, result.Size);
            Assert.True(result.IsValidBoard);
            Assert.Equal(new PixelRectangleDto(10, 20, 450, 450), result.GridBounds);
            Assert.Equal(
                new[] { new PlacedMarkDto(0, 1, CellMarkDto.Cat), new PlacedMarkDto(4, 4, CellMarkDto.Crossed) },
                result.Marks);
            Assert.Equal("check colors", Assert.Single(result.Warnings));
        }

        [Fact]
        public async Task Passes_region_colors_through()
        {
            var colors = new string?[] { "#9bd77a", null, "#7fd1c7", "#b9a3e3", "#8fb8f0", "#d6ea7c", "#f6dd72", "#f5b26b", "#c9ced6" };
            var recognizer = new FakeRecognizer(new GridRecognition(
                100, 100, new PixelRectangle(0, 0, 100, 100), TestBoards.Level337, Array.Empty<RecognizedMark>(), Array.Empty<string>(), colors));

            var result = await new AnalyzeScreenshotHandler(recognizer).HandleAsync(new AnalyzeScreenshotCommand(Stream.Null));

            Assert.Equal(colors, result.RegionColors);
        }

        [Fact]
        public async Task Without_crop_passes_null()
        {
            var recognizer = new FakeRecognizer(new GridRecognition(
                100, 100, new PixelRectangle(0, 0, 100, 100), TestBoards.Level337, Array.Empty<RecognizedMark>(), Array.Empty<string>()));

            await new AnalyzeScreenshotHandler(recognizer).HandleAsync(new AnalyzeScreenshotCommand(Stream.Null));

            Assert.True(recognizer.Called);
            Assert.Null(recognizer.LastCrop);
        }

        [Fact]
        public async Task Flags_invalid_layout_with_warning()
        {
            var regions = Enumerable.Range(0, 5).Select(_ => new int[5]).ToArray();
            var recognizer = new FakeRecognizer(new GridRecognition(
                100, 100, new PixelRectangle(0, 0, 100, 100), regions, Array.Empty<RecognizedMark>(), Array.Empty<string>()));

            var result = await new AnalyzeScreenshotHandler(recognizer).HandleAsync(new AnalyzeScreenshotCommand(Stream.Null));

            Assert.False(result.IsValidBoard);
            Assert.NotEmpty(result.Warnings);
        }

        private sealed class FakeRecognizer : IGridImageRecognizer
        {
            private readonly GridRecognition _result;

            public FakeRecognizer(GridRecognition result) => _result = result;

            public bool Called { get; private set; }

            public PixelRectangle? LastCrop { get; private set; }

            public Task<GridRecognition> RecognizeAsync(Stream image, PixelRectangle? crop = null, CancellationToken cancellationToken = default)
            {
                Called = true;
                LastCrop = crop;
                return Task.FromResult(_result);
            }
        }
    }
}
