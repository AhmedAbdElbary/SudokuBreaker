using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;

namespace SudokuBreaker.Infrastructure.Tests.ImageProcessing
{
    /// <summary>
    /// Draws MeowBreaker-like screenshots: page background, header, pastel regions, thin cell lines,
    /// thick region borders and optional cat/cross icons in the middle of cells.
    /// </summary>
    internal sealed class ScreenshotBuilder
    {
        public static readonly Rgba32[] Palette =
        {
            new(155, 215, 122), // green
            new(242, 167, 201), // pink
            new(127, 209, 199), // teal
            new(185, 163, 227), // violet
            new(143, 184, 240), // blue
            new(214, 234, 124), // lime
            new(246, 221, 114), // yellow
            new(245, 178, 107), // orange
            new(201, 206, 214), // silver
            new(238, 138, 133), // red
            new(201, 162, 126), // brown
            new(143, 224, 240), // cyan
        };

        private readonly int[][] _regions;

        public ScreenshotBuilder(int[][] regions)
        {
            _regions = regions;
        }

        public int CellSize { get; init; } = 60;

        public int Left { get; init; } = 40;

        public int Top { get; init; } = 220;

        public int CanvasWidth { get; init; }

        public int CanvasHeight { get; init; }

        public Rgba32 Background { get; init; } = new(250, 247, 240);

        public HashSet<(int Row, int Column)> Cats { get; init; } = new();

        public HashSet<(int Row, int Column)> Crosses { get; init; } = new();

        public int Size => _regions.Length;

        public int BoardSide => Size * CellSize;

        public Image<Rgba32> Build()
        {
            var width = CanvasWidth > 0 ? CanvasWidth : Left + BoardSide + 40;
            var height = CanvasHeight > 0 ? CanvasHeight : Top + BoardSide + 160;
            var image = new Image<Rgba32>(width, height, Background);

            // Header: dark "title text" and a light button, like the game's top bar.
            Fill(image, 30, 40, 260, 36, new Rgba32(60, 60, 70));
            Fill(image, width - 140, 40, 100, 36, new Rgba32(225, 225, 225));

            var regionLine = new Rgba32(40, 40, 40);
            var cellLine = new Rgba32(0, 0, 0, 40);

            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    var x = Left + (column * CellSize);
                    var y = Top + (row * CellSize);
                    Fill(image, x, y, CellSize, CellSize, Palette[_regions[row][column] % Palette.Length]);
                }
            }

            for (var k = 0; k <= Size; k++)
            {
                Blend(image, Left + (k * CellSize), Top, 1, BoardSide, cellLine);
                Blend(image, Left, Top + (k * CellSize), BoardSide, 1, cellLine);
            }

            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    var x = Left + (column * CellSize);
                    var y = Top + (row * CellSize);
                    var region = _regions[row][column];
                    if (column + 1 < Size && _regions[row][column + 1] != region)
                    {
                        Fill(image, x + CellSize - 1, y, 3, CellSize, regionLine);
                    }

                    if (row + 1 < Size && _regions[row + 1][column] != region)
                    {
                        Fill(image, x, y + CellSize - 1, CellSize, 3, regionLine);
                    }

                    if (Cats.Contains((row, column)))
                    {
                        DrawCat(image, x, y);
                    }
                    else if (Crosses.Contains((row, column)))
                    {
                        DrawCross(image, x, y);
                    }
                }
            }

            var border = Math.Max(3, CellSize / 15);
            Fill(image, Left - border, Top - border, BoardSide + (2 * border), border, regionLine);
            Fill(image, Left - border, Top + BoardSide, BoardSide + (2 * border), border, regionLine);
            Fill(image, Left - border, Top, border, BoardSide, regionLine);
            Fill(image, Left + BoardSide, Top, border, BoardSide, regionLine);

            return image;
        }

        public MemoryStream BuildPng()
        {
            using var image = Build();
            var stream = new MemoryStream();
            image.Save(stream, new PngEncoder());
            stream.Position = 0;
            return stream;
        }

        private void DrawCat(Image<Rgba32> image, int x, int y)
        {
            var c = CellSize;
            var cx = x + (c / 2);
            var cy = y + (c / 2) + (c / 20);
            var radius = c * 0.27;
            var white = new Rgba32(250, 250, 250);
            var black = new Rgba32(20, 20, 20);

            for (var py = y + (c / 6); py < y + c - (c / 6); py++)
            {
                for (var px = x + (c / 6); px < x + c - (c / 6); px++)
                {
                    var dx = px - cx;
                    var dy = py - cy;
                    var d = Math.Sqrt((dx * dx) + (dy * dy));
                    var ear = py < cy - (radius * 0.6) && Math.Abs(Math.Abs(dx) - (radius * 0.6)) < (cy - py - (radius * 0.6)) * 0.6;
                    if (d <= radius + 2 || ear)
                    {
                        image[px, py] = black;
                    }

                    if (d <= radius - 1)
                    {
                        image[px, py] = white;
                    }
                }
            }

            Fill(image, cx - (int)(radius * 0.5), cy - (int)(radius * 0.2), Math.Max(2, c / 20), Math.Max(2, c / 20), black);
            Fill(image, cx + (int)(radius * 0.35), cy - (int)(radius * 0.2), Math.Max(2, c / 20), Math.Max(2, c / 20), black);
        }

        private void DrawCross(Image<Rgba32> image, int x, int y)
        {
            var c = CellSize;
            var thickness = Math.Max(2, c / 14);
            var color = new Rgba32(70, 70, 70);
            for (var i = c / 4; i < c - (c / 4); i++)
            {
                for (var t = 0; t < thickness; t++)
                {
                    image[x + i, Math.Min(y + c - 1, y + i + t)] = color;
                    image[x + i, Math.Min(y + c - 1, y + c - 1 - i + t)] = color;
                }
            }
        }

        private static void Fill(Image<Rgba32> image, int x, int y, int width, int height, Rgba32 color)
        {
            for (var py = Math.Max(0, y); py < Math.Min(image.Height, y + height); py++)
            {
                for (var px = Math.Max(0, x); px < Math.Min(image.Width, x + width); px++)
                {
                    image[px, py] = color;
                }
            }
        }

        private static void Blend(Image<Rgba32> image, int x, int y, int width, int height, Rgba32 color)
        {
            var alpha = color.A / 255.0;
            for (var py = Math.Max(0, y); py < Math.Min(image.Height, y + height); py++)
            {
                for (var px = Math.Max(0, x); px < Math.Min(image.Width, x + width); px++)
                {
                    var p = image[px, py];
                    image[px, py] = new Rgba32(
                        (byte)((p.R * (1 - alpha)) + (color.R * alpha)),
                        (byte)((p.G * (1 - alpha)) + (color.G * alpha)),
                        (byte)((p.B * (1 - alpha)) + (color.B * alpha)));
                }
            }
        }
    }
}
