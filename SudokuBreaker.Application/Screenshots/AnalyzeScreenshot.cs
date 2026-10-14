using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Application.Screenshots
{
    /// <param name="Crop">Optional board area in source image pixels; when given, automatic board detection is skipped.</param>
    public sealed record AnalyzeScreenshotCommand(Stream Image, PixelRectangleDto? Crop = null);

    public sealed record PixelRectangleDto(int X, int Y, int Width, int Height);

    /// <param name="IsValidBoard">True when <paramref name="Regions"/> already forms a valid board that can be solved as is.</param>
    /// <param name="Marks">Cats and crosses already visible in the screenshot.</param>
    /// <param name="RegionColors">Average <c>#rrggbb</c> color per region id; null entries for regions without cells.</param>
    public sealed record ScreenshotAnalysisDto(
        int ImageWidth,
        int ImageHeight,
        PixelRectangleDto GridBounds,
        int Size,
        int[][] Regions,
        IReadOnlyList<PlacedMarkDto> Marks,
        bool IsValidBoard,
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string?>? RegionColors = null);

    /// <summary>
    /// Detects the board in a screenshot. The result is a proposal the user can correct before solving; nothing is stored.
    /// </summary>
    public sealed class AnalyzeScreenshotHandler
    {
        private readonly IGridImageRecognizer _recognizer;

        public AnalyzeScreenshotHandler(IGridImageRecognizer recognizer)
        {
            _recognizer = recognizer;
        }

        public async Task<ScreenshotAnalysisDto> HandleAsync(AnalyzeScreenshotCommand command, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            ArgumentNullException.ThrowIfNull(command.Image);

            var crop = command.Crop is { } c ? new PixelRectangle(c.X, c.Y, c.Width, c.Height) : null;
            var recognition = await _recognizer.RecognizeAsync(command.Image, crop, cancellationToken);
            var warnings = recognition.Warnings.ToList();
            var isValid = true;
            try
            {
                _ = new Board(recognition.Regions);
            }
            catch (DomainException ex)
            {
                isValid = false;
                warnings.Add(ex.Message);
            }

            var bounds = recognition.GridBounds;
            return new ScreenshotAnalysisDto(
                recognition.ImageWidth,
                recognition.ImageHeight,
                new PixelRectangleDto(bounds.X, bounds.Y, bounds.Width, bounds.Height),
                recognition.Regions.Length,
                recognition.Regions,
                recognition.Marks
                    .Select(m => new PlacedMarkDto(m.Row, m.Column, (CellMarkDto)m.Mark))
                    .ToList(),
                isValid,
                warnings,
                recognition.RegionColors);
        }
    }
}
