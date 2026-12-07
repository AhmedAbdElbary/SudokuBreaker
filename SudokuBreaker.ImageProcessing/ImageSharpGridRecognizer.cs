using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Detects a MeowBreaker board in a screenshot: locate the colored board, find the N x N grid lines,
    /// sample each cell's color near its border and cluster the colors in Lab space into N regions.
    /// </summary>
    public sealed class ImageSharpGridRecognizer : IGridImageRecognizer
    {
        /// <summary>
        /// Large screenshots are scaled down first; this keeps analysis fast without losing thin grid lines.
        /// </summary>
        public const int MaxAnalysisSide = 1600;

        public const long MaxPixels = 40_000_000;

        public const int MinCropSide = 40;

        private const double LowConfidence = 0.15;

        public async Task<GridRecognition> RecognizeAsync(Stream image, PixelRectangle? crop = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(image);

            using var loaded = await LoadAsync(image, cancellationToken);
            var sourceWidth = loaded.Width;
            var sourceHeight = loaded.Height;
            var sourceCrop = crop is null ? null : ClampCrop(crop, sourceWidth, sourceHeight);
            var scale = Math.Min(1.0, MaxAnalysisSide / (double)Math.Max(sourceWidth, sourceHeight));
            if (scale < 1.0)
            {
                loaded.Mutate(context => context.Resize(
                    Math.Max(1, (int)Math.Round(sourceWidth * scale)),
                    Math.Max(1, (int)Math.Round(sourceHeight * scale))));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var picture = Picture.From(loaded);

            var board = sourceCrop is { } c
                ? ToAnalysis(c, scale, picture.Width, picture.Height)
                : BoardLocator.Locate(picture)
                    ?? throw new ImageRecognitionException("No MeowBreaker board was found in the screenshot. Try cropping it to the board.");

            cancellationToken.ThrowIfCancellationRequested();
            var grid = GridDetector.Detect(picture, board)
                ?? throw new ImageRecognitionException("The board in the screenshot is too small to read.");

            cancellationToken.ThrowIfCancellationRequested();
            var colors = new LabColor[grid.Size, grid.Size];
            var rgbs = new (int R, int G, int B)[grid.Size, grid.Size];
            var marks = new List<RecognizedMark>();
            for (var row = 0; row < grid.Size; row++)
            {
                for (var column = 0; column < grid.Size; column++)
                {
                    int left = grid.Columns[column], top = grid.Rows[row], right = grid.Columns[column + 1], bottom = grid.Rows[row + 1];
                    var background = RegionClusterer.SampleCellRgb(picture, left, top, right, bottom);
                    colors[row, column] = LabColor.FromRgb(background.R, background.G, background.B);
                    rgbs[row, column] = (background.R, background.G, background.B);

                    var mark = MarkClassifier.Classify(picture, left, top, right, bottom, background);
                    if (mark != CellMark.None)
                    {
                        marks.Add(new RecognizedMark(row, column, mark));
                    }
                }
            }

            var (regions, warnings) = RegionClusterer.Cluster(colors, grid.Size);
            if (grid.Confidence < LowConfidence)
            {
                warnings.Insert(0, $"The grid lines are faint; the board was read as {grid.Size} x {grid.Size}. Check the size before solving.");
            }

            var sums = new long[grid.Size, 4];
            for (var row = 0; row < grid.Size; row++)
            {
                for (var column = 0; column < grid.Size; column++)
                {
                    var id = regions[row][column];
                    if (id < 0 || id >= grid.Size)
                    {
                        continue;
                    }

                    sums[id, 0] += rgbs[row, column].R;
                    sums[id, 1] += rgbs[row, column].G;
                    sums[id, 2] += rgbs[row, column].B;
                    sums[id, 3]++;
                }
            }

            var regionColors = new string?[grid.Size];
            for (var id = 0; id < grid.Size; id++)
            {
                var n = sums[id, 3];
                regionColors[id] = n == 0 ? null : $"#{sums[id, 0] / n:x2}{sums[id, 1] / n:x2}{sums[id, 2] / n:x2}";
            }

            var bounds = new PixelRectangle(
                ToSource(board.X, scale, sourceWidth),
                ToSource(board.Y, scale, sourceHeight),
                ToSource(board.Width, scale, sourceWidth),
                ToSource(board.Height, scale, sourceHeight));
            return new GridRecognition(sourceWidth, sourceHeight, bounds, regions, marks, warnings, regionColors);
        }

        private static PixelRectangle ClampCrop(PixelRectangle crop, int width, int height)
        {
            var x = Math.Clamp(crop.X, 0, width);
            var y = Math.Clamp(crop.Y, 0, height);
            var right = Math.Clamp(crop.X + crop.Width, 0, width);
            var bottom = Math.Clamp(crop.Y + crop.Height, 0, height);
            if (right - x < MinCropSide || bottom - y < MinCropSide)
            {
                throw new ImageRecognitionException(
                    $"The crop area must lie inside the {width} x {height} image and be at least {MinCropSide} pixels wide and high.");
            }

            return new PixelRectangle(x, y, right - x, bottom - y);
        }

        private static PixelRect ToAnalysis(PixelRectangle crop, double scale, int width, int height)
        {
            var x = Math.Clamp((int)Math.Round(crop.X * scale), 0, width - 1);
            var y = Math.Clamp((int)Math.Round(crop.Y * scale), 0, height - 1);
            var right = Math.Clamp((int)Math.Round((crop.X + crop.Width) * scale), x + 1, width);
            var bottom = Math.Clamp((int)Math.Round((crop.Y + crop.Height) * scale), y + 1, height);
            return new PixelRect(x, y, right - x, bottom - y);
        }

        private static async Task<Image<Rgba32>> LoadAsync(Stream source, CancellationToken cancellationToken)
        {
            var stream = source;
            MemoryStream? buffer = null;
            if (!source.CanSeek)
            {
                buffer = new MemoryStream();
                await source.CopyToAsync(buffer, cancellationToken);
                buffer.Position = 0;
                stream = buffer;
            }

            try
            {
                var start = stream.Position;
                var info = await Image.IdentifyAsync(stream, cancellationToken);
                if ((long)info.Width * info.Height > MaxPixels)
                {
                    throw new ImageRecognitionException(
                        $"The image is too large ({info.Width} x {info.Height}). Use a screenshot below {MaxPixels / 1_000_000} megapixels.");
                }

                stream.Position = start;
                return await Image.LoadAsync<Rgba32>(stream, cancellationToken);
            }
            catch (UnknownImageFormatException ex)
            {
                throw new ImageRecognitionException("The file is not a supported image.", ex);
            }
            catch (InvalidImageContentException ex)
            {
                throw new ImageRecognitionException("The image is damaged and cannot be read.", ex);
            }
            catch (NotSupportedException ex)
            {
                throw new ImageRecognitionException("The image format is not supported.", ex);
            }
            finally
            {
                if (buffer is not null)
                {
                    await buffer.DisposeAsync();
                }
            }
        }

        private static int ToSource(int value, double scale, int limit) =>
            Math.Clamp((int)Math.Round(value / scale), 0, limit);
    }
}
