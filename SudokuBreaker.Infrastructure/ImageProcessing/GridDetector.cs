namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Finds N and the cell boundaries inside the located board by looking for evenly spaced lines.
    /// </summary>
    internal static class GridDetector
    {
        public const int MinSize = 5;
        public const int MaxSize = 12;

        private const int LineThreshold = 18;

        /// <param name="Columns">N + 1 x positions of the vertical cell boundaries.</param>
        /// <param name="Rows">N + 1 y positions of the horizontal cell boundaries.</param>
        /// <param name="Confidence">Contrast between line positions and cell centers (0..1); low values mean an unclear grid.</param>
        public sealed record GridLayout(int Size, int[] Columns, int[] Rows, double Confidence);

        public static GridLayout? Detect(Picture picture, PixelRect board)
        {
            if (board.Width < MinSize * 4 || board.Height < MinSize * 4)
            {
                return null;
            }

            var columnProfile = Profile(picture, board, vertical: true);
            var rowProfile = Profile(picture, board, vertical: false);

            GridLayout? best = null;
            var bestScore = double.MinValue;
            for (var size = MinSize; size <= MaxSize; size++)
            {
                var columns = Score(columnProfile, size);
                var rows = Score(rowProfile, size);
                var score = Math.Min(columns.Contrast, rows.Contrast) + ((columns.Contrast + rows.Contrast) / 4);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = new GridLayout(
                        size,
                        columns.Lines.Select(x => board.X + x).ToArray(),
                        rows.Lines.Select(y => board.Y + y).ToArray(),
                        Math.Min(columns.Contrast, rows.Contrast));
                }
            }

            return best;
        }

        /// <summary>
        /// For each column (or row) of the board, the share of pixels that look like part of a line:
        /// clearly darker or lighter than the pixels a few steps to either side. Lines cross the whole board,
        /// icons inside cells do not, so lines stand out.
        /// </summary>
        private static double[] Profile(Picture picture, PixelRect board, bool vertical)
        {
            var length = vertical ? board.Width : board.Height;
            var across = vertical ? board.Height : board.Width;
            var offset = Math.Max(2, length / 120);
            var step = Math.Max(1, across / 400);
            var profile = new double[length];

            for (var i = 0; i < length; i++)
            {
                var hits = 0;
                var total = 0;
                for (var j = 0; j < across; j += step)
                {
                    int x, y, x1, y1, x2, y2;
                    if (vertical)
                    {
                        x = board.X + i;
                        y = board.Y + j;
                        x1 = Math.Max(board.X, x - offset);
                        x2 = Math.Min(board.Right - 1, x + offset);
                        y1 = y2 = y;
                    }
                    else
                    {
                        x = board.X + j;
                        y = board.Y + i;
                        y1 = Math.Max(board.Y, y - offset);
                        y2 = Math.Min(board.Bottom - 1, y + offset);
                        x1 = x2 = x;
                    }

                    total++;
                    var here = picture.Luminance(x, y);
                    var sides = (picture.Luminance(x1, y1) + picture.Luminance(x2, y2)) / 2;
                    if (Math.Abs(here - sides) > LineThreshold
                        || picture.Difference(x1, y1, x2, y2) > LineThreshold * 2)
                    {
                        hits++;
                    }
                }

                profile[i] = total == 0 ? 0 : hits / (double)total;
            }

            return profile;
        }

        /// <summary>
        /// Compares the line strength where the N-1 inner lines should be with the strength at the cell centers.
        /// A sub-multiple of the real size has real lines at its "centers", and a multiple has no lines at half its positions,
        /// so both score lower than the real size.
        /// </summary>
        private static (double Contrast, int[] Lines) Score(double[] profile, int size)
        {
            var length = profile.Length;
            var cell = length / (double)size;
            var tolerance = Math.Max(1, (int)Math.Round(cell * 0.12));

            var lines = new int[size + 1];
            lines[0] = 0;
            lines[size] = length;
            double lineSum = 0, centerSum = 0;

            for (var k = 1; k < size; k++)
            {
                var (position, strength) = Peak(profile, (int)Math.Round(k * cell), tolerance);
                lines[k] = position;
                lineSum += strength;
            }

            for (var k = 0; k < size; k++)
            {
                centerSum += Peak(profile, (int)Math.Round((k + 0.5) * cell), tolerance).Strength;
            }

            var contrast = (lineSum / (size - 1)) - (centerSum / size);
            return (contrast, lines);
        }

        private static (int Position, double Strength) Peak(double[] profile, int center, int tolerance)
        {
            var bestPosition = Math.Clamp(center, 0, profile.Length - 1);
            var bestStrength = double.MinValue;
            for (var i = Math.Max(0, center - tolerance); i <= Math.Min(profile.Length - 1, center + tolerance); i++)
            {
                if (profile[i] > bestStrength)
                {
                    bestStrength = profile[i];
                    bestPosition = i;
                }
            }

            return (bestPosition, bestStrength);
        }
    }
}
