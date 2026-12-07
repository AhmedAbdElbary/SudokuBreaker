namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Finds the colored board in a screenshot: the largest, roughly square blob of region colors.
    /// </summary>
    internal static class BoardLocator
    {
        private const int TargetSide = 300;
        private const double MinSquareness = 0.7;
        private const double MinFill = 0.5;
        private const int MinBlocks = 10;

        public static PixelRect? Locate(Picture picture)
        {
            var block = Math.Max(1, (int)Math.Ceiling(Math.Max(picture.Width, picture.Height) / (double)TargetSide));
            var small = Downsample(picture, block);
            var background = EstimateBackground(small);

            var mask = new bool[small.Width * small.Height];
            for (var i = 0; i < mask.Length; i++)
            {
                mask[i] = IsBoardColor(small.R[i], small.G[i], small.B[i], background);
            }

            var coarse = LargestBoardComponent(mask, Dilate(mask, small.Width, small.Height), small.Width, small.Height);
            if (coarse is not { } c)
            {
                return null;
            }

            var rect = new PixelRect(
                c.X * block,
                c.Y * block,
                Math.Min(picture.Width, c.Right * block) - (c.X * block),
                Math.Min(picture.Height, c.Bottom * block) - (c.Y * block));
            return Refine(picture, rect, block, background);
        }

        /// <summary>
        /// Region colors are pastel (saturated) or at least clearly different from the page; text and grid lines are dark.
        /// </summary>
        internal static bool IsBoardColor(double r, double g, double b, (double R, double G, double B) background)
        {
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var saturation = max <= 0 ? 0 : (max - min) / max;
            if (saturation > 0.2 && max > 80)
            {
                return true;
            }

            var dr = r - background.R;
            var dg = g - background.G;
            var db = b - background.B;
            return Picture.Luma(r, g, b) > 70 && Math.Sqrt((dr * dr) + (dg * dg) + (db * db)) > 60;
        }

        private static SmallPicture Downsample(Picture picture, int block)
        {
            var width = (picture.Width + block - 1) / block;
            var height = (picture.Height + block - 1) / block;
            var r = new double[width * height];
            var g = new double[width * height];
            var b = new double[width * height];

            for (var by = 0; by < height; by++)
            {
                for (var bx = 0; bx < width; bx++)
                {
                    double sr = 0, sg = 0, sb = 0;
                    var count = 0;
                    for (var y = by * block; y < Math.Min(picture.Height, (by + 1) * block); y++)
                    {
                        for (var x = bx * block; x < Math.Min(picture.Width, (bx + 1) * block); x++)
                        {
                            sr += picture.R(x, y);
                            sg += picture.G(x, y);
                            sb += picture.B(x, y);
                            count++;
                        }
                    }

                    var i = (by * width) + bx;
                    r[i] = sr / count;
                    g[i] = sg / count;
                    b[i] = sb / count;
                }
            }

            return new SmallPicture(width, height, r, g, b);
        }

        /// <summary>
        /// Most common color along the image frame.
        /// </summary>
        private static (double R, double G, double B) EstimateBackground(SmallPicture small)
        {
            var buckets = new Dictionary<int, (double R, double G, double B, int Count)>();
            void Add(int x, int y)
            {
                var i = (y * small.Width) + x;
                var key = ((int)small.R[i] >> 4 << 8) | ((int)small.G[i] >> 4 << 4) | ((int)small.B[i] >> 4);
                buckets.TryGetValue(key, out var bucket);
                buckets[key] = (bucket.R + small.R[i], bucket.G + small.G[i], bucket.B + small.B[i], bucket.Count + 1);
            }

            for (var x = 0; x < small.Width; x++)
            {
                Add(x, 0);
                Add(x, small.Height - 1);
            }

            for (var y = 1; y < small.Height - 1; y++)
            {
                Add(0, y);
                Add(small.Width - 1, y);
            }

            var best = buckets.Values.MaxBy(bucket => bucket.Count);
            return (best.R / best.Count, best.G / best.Count, best.B / best.Count);
        }

        /// <summary>
        /// Bridges the thin grid lines so a board becomes one connected blob.
        /// </summary>
        private static bool[] Dilate(bool[] mask, int width, int height)
        {
            var result = new bool[mask.Length];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    if (!mask[(y * width) + x])
                    {
                        continue;
                    }

                    for (var dy = -1; dy <= 1; dy++)
                    {
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            var nx = x + dx;
                            var ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < width && ny < height)
                            {
                                result[(ny * width) + nx] = true;
                            }
                        }
                    }
                }
            }

            return result;
        }

        private static PixelRect? LargestBoardComponent(bool[] mask, bool[] connected, int width, int height)
        {
            var visited = new bool[mask.Length];
            var queue = new Queue<int>();
            PixelRect? best = null;
            var bestScore = 0.0;

            for (var start = 0; start < mask.Length; start++)
            {
                if (!connected[start] || visited[start])
                {
                    continue;
                }

                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, count = 0;
                visited[start] = true;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var i = queue.Dequeue();
                    var x = i % width;
                    var y = i / width;
                    if (mask[i])
                    {
                        count++;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }

                    if (x > 0) Visit(i - 1);
                    if (x < width - 1) Visit(i + 1);
                    if (y > 0) Visit(i - width);
                    if (y < height - 1) Visit(i + width);
                }

                if (count == 0)
                {
                    continue;
                }

                var w = maxX - minX + 1;
                var h = maxY - minY + 1;
                var squareness = Math.Min(w, h) / (double)Math.Max(w, h);
                var fill = count / (double)(w * h);
                if (Math.Min(w, h) < MinBlocks || squareness < MinSquareness || fill < MinFill)
                {
                    continue;
                }

                var score = count * squareness;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = new PixelRect(minX, minY, w, h);
                }
            }

            return best;

            void Visit(int i)
            {
                if (connected[i] && !visited[i])
                {
                    visited[i] = true;
                    queue.Enqueue(i);
                }
            }
        }

        /// <summary>
        /// Moves each coarse edge to the outermost full-resolution row/column that is mostly board colored.
        /// </summary>
        private static PixelRect Refine(Picture picture, PixelRect rect, int block, (double R, double G, double B) background)
        {
            if (block == 1)
            {
                return rect;
            }

            var band = 2 * block;
            var midX0 = rect.X + (rect.Width / 4);
            var midX1 = rect.Right - (rect.Width / 4);
            var midY0 = rect.Y + (rect.Height / 4);
            var midY1 = rect.Bottom - (rect.Height / 4);

            double ColumnCoverage(int x) => Coverage(picture, background, x, x + 1, midY0, midY1);
            double RowCoverage(int y) => Coverage(picture, background, midX0, midX1, y, y + 1);

            var left = Scan(Math.Max(0, rect.X - band), Math.Min(picture.Width - 1, rect.X + band), 1, ColumnCoverage) ?? rect.X;
            var right = Scan(Math.Min(picture.Width - 1, rect.Right + band), Math.Max(0, rect.Right - band), -1, ColumnCoverage) ?? (rect.Right - 1);
            var top = Scan(Math.Max(0, rect.Y - band), Math.Min(picture.Height - 1, rect.Y + band), 1, RowCoverage) ?? rect.Y;
            var bottom = Scan(Math.Min(picture.Height - 1, rect.Bottom + band), Math.Max(0, rect.Bottom - band), -1, RowCoverage) ?? (rect.Bottom - 1);

            return right > left && bottom > top
                ? new PixelRect(left, top, right - left + 1, bottom - top + 1)
                : rect;
        }

        private static int? Scan(int from, int to, int step, Func<int, double> coverage)
        {
            for (var i = from; step > 0 ? i <= to : i >= to; i += step)
            {
                if (coverage(i) >= 0.5)
                {
                    return i;
                }
            }

            return null;
        }

        private static double Coverage(Picture picture, (double R, double G, double B) background, int x0, int x1, int y0, int y1)
        {
            var hits = 0;
            var total = 0;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    total++;
                    if (IsBoardColor(picture.R(x, y), picture.G(x, y), picture.B(x, y), background))
                    {
                        hits++;
                    }
                }
            }

            return total == 0 ? 0 : hits / (double)total;
        }

        private sealed record SmallPicture(int Width, int Height, double[] R, double[] G, double[] B);
    }
}
