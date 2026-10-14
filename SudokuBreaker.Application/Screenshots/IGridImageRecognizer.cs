using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Application.Screenshots
{
    /// <summary>
    /// Port for turning a screenshot of a MeowBreaker board into a region layout.
    /// </summary>
    public interface IGridImageRecognizer
    {
        /// <param name="crop">Optional area of the board in source image pixels. When given, board detection is skipped.</param>
        /// <exception cref="ImageRecognitionException">The image cannot be read or no board was found in it.</exception>
        Task<GridRecognition> RecognizeAsync(Stream image, PixelRectangle? crop = null, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Rectangle in source image pixels.
    /// </summary>
    public sealed record PixelRectangle(int X, int Y, int Width, int Height);

    /// <summary>
    /// A cat or cross found in a cell of the screenshot.
    /// </summary>
    public sealed record RecognizedMark(int Row, int Column, CellMark Mark);

    /// <param name="GridBounds">Area of the detected cells, in source image pixels.</param>
    /// <param name="Regions">N x N region ids numbered 0..N-1 in order of first appearance (row by row).</param>
    /// <param name="Marks">Cats and crosses already drawn on the board; empty cells are not listed.</param>
    /// <param name="Warnings">Hints about uncertain detection the user should double check.</param>
    /// <param name="RegionColors">Average <c>#rrggbb</c> color per region id; null entries for regions without cells.</param>
    public sealed record GridRecognition(
        int ImageWidth,
        int ImageHeight,
        PixelRectangle GridBounds,
        int[][] Regions,
        IReadOnlyList<RecognizedMark> Marks,
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string?>? RegionColors = null);

    /// <summary>
    /// The screenshot could not be decoded or does not contain a recognizable board.
    /// </summary>
    public sealed class ImageRecognitionException : Exception
    {
        public ImageRecognitionException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
