using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Infrastructure.ImageProcessing;

namespace SudokuBreaker.Infrastructure.Tests.ImageProcessing
{
    public class ImageSharpGridRecognizerTests
    {
        /// <summary>
        /// Level 337: G=0 P=1 T=2 V=3 B=4 L=5 Y=6 O=7 S=8.
        /// </summary>
        internal static readonly int[][] Level337 =
        {
            new[] { 0, 0, 1, 1, 2, 2, 2, 2, 2 },
            new[] { 3, 0, 0, 1, 2, 4, 4, 4, 2 },
            new[] { 3, 0, 0, 1, 1, 4, 2, 4, 2 },
            new[] { 3, 3, 1, 1, 4, 4, 2, 2, 2 },
            new[] { 3, 1, 1, 4, 4, 5, 5, 2, 6 },
            new[] { 3, 3, 1, 4, 4, 4, 4, 4, 6 },
            new[] { 3, 1, 1, 1, 1, 7, 4, 6, 6 },
            new[] { 3, 1, 3, 1, 8, 7, 4, 4, 4 },
            new[] { 3, 3, 3, 7, 7, 7, 7, 7, 7 },
        };

        private readonly ImageSharpGridRecognizer _recognizer = new();

        [Fact]
        public async Task Recognizes_level_337_layout_and_bounds()
        {
            var builder = new ScreenshotBuilder(Level337);
            using var png = builder.BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            Assert.Equal(Canonical(Level337), result.Regions);
            AssertBounds(result.GridBounds, builder.Left, builder.Top, builder.BoardSide, tolerance: 8);
            Assert.Empty(result.Warnings);
        }

        [Fact]
        public async Task Reports_the_average_screenshot_color_of_each_region()
        {
            using var png = new ScreenshotBuilder(Level337).BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            Assert.NotNull(result.RegionColors);
            Assert.Equal(9, result.RegionColors!.Count);
            for (var id = 0; id < 9; id++)
            {
                var color = result.RegionColors[id];
                Assert.NotNull(color);
                Assert.Matches("^#[0-9a-f]{6}$", color);
                var expected = ScreenshotBuilder.Palette[id];
                Assert.InRange(Convert.ToInt32(color!.Substring(1, 2), 16), expected.R - 8, expected.R + 8);
                Assert.InRange(Convert.ToInt32(color.Substring(3, 2), 16), expected.G - 8, expected.G + 8);
                Assert.InRange(Convert.ToInt32(color.Substring(5, 2), 16), expected.B - 8, expected.B + 8);
            }
        }

        [Fact]
        public async Task Ignores_cats_and_crosses_drawn_in_cells()
        {
            var builder = new ScreenshotBuilder(Level337)
            {
                Cats = new() { (0, 1), (2, 5), (8, 3) },
                Crosses = new() { (1, 1), (4, 4), (6, 7), (7, 0) }
            };
            using var png = builder.BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            Assert.Equal(Canonical(Level337), result.Regions);
        }

        [Theory]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(10)]
        [InlineData(12)]
        public async Task Detects_board_size(int size)
        {
            var regions = Diagonals(size);
            var builder = new ScreenshotBuilder(regions) { CellSize = size > 10 ? 44 : 56 };
            using var png = builder.BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            Assert.Equal(size, result.Regions.Length);
            Assert.Equal(Canonical(regions), result.Regions);
        }

        [Fact]
        public async Task Handles_large_phone_screenshot_that_is_downscaled_and_jpeg_compressed()
        {
            var builder = new ScreenshotBuilder(Level337)
            {
                CellSize = 130,
                Left = 25,
                Top = 600,
                CanvasWidth = 1220,
                CanvasHeight = 2600,
                Cats = new() { (3, 3) }
            };
            using var image = builder.Build();
            using var jpeg = new MemoryStream();
            await image.SaveAsync(jpeg, new JpegEncoder { Quality = 80 });
            jpeg.Position = 0;

            var result = await _recognizer.RecognizeAsync(jpeg);

            Assert.Equal(1220, result.ImageWidth);
            Assert.Equal(2600, result.ImageHeight);
            Assert.Equal(Canonical(Level337), result.Regions);
            AssertBounds(result.GridBounds, builder.Left, builder.Top, builder.BoardSide, tolerance: 16);
        }

        [Fact]
        public async Task Reads_from_non_seekable_streams()
        {
            using var png = new ScreenshotBuilder(Level337).BuildPng();
            using var forwardOnly = new ForwardOnlyStream(png);

            var result = await _recognizer.RecognizeAsync(forwardOnly);

            Assert.Equal(9, result.Regions.Length);
        }

        [Fact]
        public async Task Rejects_files_that_are_not_images()
        {
            using var text = new MemoryStream("definitely not a png"u8.ToArray());

            await Assert.ThrowsAsync<ImageRecognitionException>(() => _recognizer.RecognizeAsync(text));
        }

        [Fact]
        public async Task Rejects_images_without_a_board()
        {
            using var image = new Image<Rgba32>(400, 700, new Rgba32(250, 247, 240));
            for (var y = 40; y < 70; y++)
            {
                for (var x = 40; x < 340; x++)
                {
                    image[x, y] = new Rgba32(47, 79, 79);
                }
            }

            using var png = new MemoryStream();
            await image.SaveAsPngAsync(png);
            png.Position = 0;

            await Assert.ThrowsAsync<ImageRecognitionException>(() => _recognizer.RecognizeAsync(png));
        }

        [Fact]
        public async Task Detects_cats_and_crosses()
        {
            var builder = new ScreenshotBuilder(Level337)
            {
                Cats = new() { (0, 1), (2, 5), (8, 3) },
                Crosses = new() { (1, 1), (4, 4), (6, 7), (7, 0) }
            };
            using var png = builder.BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            var cats = result.Marks.Where(m => m.Mark == CellMark.Cat).Select(m => (m.Row, m.Column)).ToHashSet();
            var crosses = result.Marks.Where(m => m.Mark == CellMark.Crossed).Select(m => (m.Row, m.Column)).ToHashSet();
            Assert.Equal(builder.Cats, cats);
            Assert.Equal(builder.Crosses, crosses);
        }

        [Fact]
        public async Task Detects_marks_in_downscaled_jpeg()
        {
            var builder = new ScreenshotBuilder(Level337)
            {
                CellSize = 130,
                Left = 25,
                Top = 600,
                CanvasWidth = 1220,
                CanvasHeight = 2600,
                Cats = new() { (3, 3) },
                Crosses = new() { (0, 0), (8, 8) }
            };
            using var image = builder.Build();
            using var jpeg = new MemoryStream();
            await image.SaveAsync(jpeg, new JpegEncoder { Quality = 80 });
            jpeg.Position = 0;

            var result = await _recognizer.RecognizeAsync(jpeg);

            Assert.Equal(
                new[] { new RecognizedMark(0, 0, CellMark.Crossed), new RecognizedMark(3, 3, CellMark.Cat), new RecognizedMark(8, 8, CellMark.Crossed) },
                result.Marks);
        }

        [Fact]
        public async Task Empty_board_has_no_marks()
        {
            using var png = new ScreenshotBuilder(Level337).BuildPng();

            var result = await _recognizer.RecognizeAsync(png);

            Assert.Empty(result.Marks);
        }

        [Fact]
        public async Task Uses_crop_rectangle_instead_of_detecting_the_board()
        {
            // A large saturated block next to the board would win automatic detection; the crop selects the real board.
            var builder = new ScreenshotBuilder(Level337) { CanvasWidth = 1000, Cats = new() { (2, 5) } };
            using var image = builder.Build();
            for (var y = 100; y < 900; y++)
            {
                for (var x = 620; x < 990; x++)
                {
                    image[x, y] = new Rgba32(240, 120, 40);
                }
            }

            using var png = new MemoryStream();
            await image.SaveAsPngAsync(png);
            png.Position = 0;

            var crop = new PixelRectangle(builder.Left, builder.Top, builder.BoardSide, builder.BoardSide);
            var result = await _recognizer.RecognizeAsync(png, crop);

            Assert.Equal(Canonical(Level337), result.Regions);
            Assert.Equal(crop, result.GridBounds);
            Assert.Equal(new RecognizedMark(2, 5, CellMark.Cat), Assert.Single(result.Marks));
        }

        [Fact]
        public async Task Crop_is_given_in_source_pixels_for_downscaled_images()
        {
            var builder = new ScreenshotBuilder(Level337) { CellSize = 130, Left = 25, Top = 600, CanvasWidth = 1220, CanvasHeight = 2600 };
            using var png = builder.BuildPng();
            var crop = new PixelRectangle(builder.Left, builder.Top, builder.BoardSide, builder.BoardSide);

            var result = await _recognizer.RecognizeAsync(png, crop);

            Assert.Equal(Canonical(Level337), result.Regions);
            AssertBounds(result.GridBounds, builder.Left, builder.Top, builder.BoardSide, tolerance: 2);
        }

        [Fact]
        public async Task Rejects_crop_outside_the_image()
        {
            using var png = new ScreenshotBuilder(Level337).BuildPng();

            await Assert.ThrowsAsync<ImageRecognitionException>(
                () => _recognizer.RecognizeAsync(png, new PixelRectangle(5000, 5000, 100, 100)));
        }

        /// <summary>
        /// Runs against a real game screenshot
        /// </summary>
        [Fact]
        public async Task Recognizes_real_level_337_screenshot_when_available()
        {
            var path = new[] { "level337.png", "level337.jpg", "level337.jpeg" }
                .Select(name => Path.Combine(AppContext.BaseDirectory, "Fixtures", name))
                .FirstOrDefault(File.Exists);
            if (path is null)
            {
                return;
            }

            await using var file = File.OpenRead(path);
            var result = await _recognizer.RecognizeAsync(file);

            Assert.Equal(Canonical(Level337), result.Regions);
        }

        internal static int[][] Canonical(int[][] regions)
        {
            var map = new Dictionary<int, int>();
            return regions
                .Select(row => row.Select(id => map.TryGetValue(id, out var v) ? v : map[id] = map.Count).ToArray())
                .ToArray();
        }

        /// <summary>
        /// Valid layout where region k is every cell with (row + column) mod N = k; adjacent cells always differ.
        /// </summary>
        private static int[][] Diagonals(int size) =>
            Enumerable.Range(0, size)
                .Select(row => Enumerable.Range(0, size).Select(column => (row + column) % size).ToArray())
                .ToArray();

        private static void AssertBounds(PixelRectangle bounds, int left, int top, int side, int tolerance)
        {
            Assert.InRange(bounds.X, left - tolerance, left + tolerance);
            Assert.InRange(bounds.Y, top - tolerance, top + tolerance);
            Assert.InRange(bounds.Width, side - (2 * tolerance), side + (2 * tolerance));
            Assert.InRange(bounds.Height, side - (2 * tolerance), side + (2 * tolerance));
        }

        private sealed class ForwardOnlyStream : Stream
        {
            private readonly Stream _inner;

            public ForwardOnlyStream(Stream inner) => _inner = inner;

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
