using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Decides whether a cell shows a cat (black and white face), a cross (dark diagonal strokes) or nothing,
    /// by looking at the middle of the cell compared to the cell's own background color.
    /// </summary>
    internal static class MarkClassifier
    {
        private const double CatWhiteShare = 0.15;
        private const double CatDarkShare = 0.03;
        private const double CrossDarkShare = 0.05;
        private const double CrossWhiteLimit = 0.05;
        private const double CrossDiagonalShare = 0.6;

        public static CellMark Classify(Picture picture, int left, int top, int right, int bottom, (byte R, byte G, byte B) background)
        {
            var width = right - left;
            var height = bottom - top;
            if (width < 8 || height < 8)
            {
                return CellMark.None;
            }

            var marginX = (int)Math.Round(width * 0.2);
            var marginY = (int)Math.Round(height * 0.2);
            var x0 = left + marginX;
            var y0 = top + marginY;
            var x1 = right - marginX;
            var y1 = bottom - marginY;
            var areaWidth = x1 - x0;
            var areaHeight = y1 - y0;
            if (areaWidth <= 0 || areaHeight <= 0)
            {
                return CellMark.None;
            }

            var backgroundLuma = Picture.Luma(background.R, background.G, background.B);
            var darkLimit = Math.Min(110, backgroundLuma - 60);
            var whiteLimit = Math.Max(220, backgroundLuma + 20);
            var band = Math.Max(2, areaWidth * 0.14);

            var total = 0;
            var dark = 0;
            var white = 0;
            var diagonal = 0;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    total++;
                    var luma = picture.Luminance(x, y);
                    if (luma < darkLimit)
                    {
                        dark++;
                        var u = (x - x0) / (double)areaWidth;
                        var v = (y - y0) / (double)areaHeight;
                        var distance = Math.Min(Math.Abs(u - v), Math.Abs(u + v - 1)) * areaWidth;
                        if (distance <= band)
                        {
                            diagonal++;
                        }
                    }
                    else if (luma > whiteLimit && IsNeutral(picture.R(x, y), picture.G(x, y), picture.B(x, y)))
                    {
                        white++;
                    }
                }
            }

            var darkShare = dark / (double)total;
            var whiteShare = white / (double)total;
            if (whiteShare >= CatWhiteShare && darkShare >= CatDarkShare)
            {
                return CellMark.Cat;
            }

            if (darkShare >= CrossDarkShare && whiteShare < CrossWhiteLimit && diagonal >= dark * CrossDiagonalShare)
            {
                return CellMark.Crossed;
            }

            return CellMark.None;
        }

        private static bool IsNeutral(byte r, byte g, byte b)
        {
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            return max - min <= 30;
        }
    }
}
