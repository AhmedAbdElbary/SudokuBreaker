namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Reads one color per cell and groups the cells into exactly N regions.
    /// </summary>
    internal static class RegionClusterer
    {
        /// <summary>
        /// Distance in Lab above which two cells are unlikely to share a region.
        /// </summary>
        public const double MergeWarningDistance = 12;

        /// <summary>
        /// Distance in Lab below which two different regions are easy to confuse.
        /// </summary>
        public const double SimilarColorDistance = 10;

        /// <summary>
        /// Color of a cell taken from a band just inside its border, not the middle where cats and crosses are drawn.
        /// The per-channel median ignores grid lines and parts of icons that reach the band.
        /// </summary>
        public static LabColor SampleCell(Picture picture, int left, int top, int right, int bottom)
        {
            var (red, green, blue) = SampleCellRgb(picture, left, top, right, bottom);
            return LabColor.FromRgb(red, green, blue);
        }

        /// <summary>
        /// Median RGB of the band just inside the cell border.
        /// </summary>
        public static (byte R, byte G, byte B) SampleCellRgb(Picture picture, int left, int top, int right, int bottom)
        {
            var width = right - left;
            var height = bottom - top;
            var outerX = Math.Max(1, (int)Math.Round(width * 0.12));
            var outerY = Math.Max(1, (int)Math.Round(height * 0.12));
            var innerX = Math.Max(outerX + 1, (int)Math.Round(width * 0.28));
            var innerY = Math.Max(outerY + 1, (int)Math.Round(height * 0.28));

            var r = new List<byte>();
            var g = new List<byte>();
            var b = new List<byte>();
            for (var y = top + outerY; y < bottom - outerY; y++)
            {
                var inBandY = y < top + innerY || y >= bottom - innerY;
                for (var x = left + outerX; x < right - outerX; x++)
                {
                    var inBandX = x < left + innerX || x >= right - innerX;
                    if (inBandX || inBandY)
                    {
                        r.Add(picture.R(x, y));
                        g.Add(picture.G(x, y));
                        b.Add(picture.B(x, y));
                    }
                }
            }

            if (r.Count == 0)
            {
                var cx = Math.Clamp(left + (width / 2), 0, picture.Width - 1);
                var cy = Math.Clamp(top + (height / 2), 0, picture.Height - 1);
                return (picture.R(cx, cy), picture.G(cx, cy), picture.B(cx, cy));
            }

            return (Median(r), Median(g), Median(b));
        }

        /// <summary>
        /// Average-linkage agglomerative clustering into exactly <paramref name="regionCount"/> groups,
        /// numbered by first appearance row by row.
        /// </summary>
        public static (int[][] Regions, List<string> Warnings) Cluster(LabColor[,] colors, int regionCount)
        {
            var size = colors.GetLength(0);
            var clusters = new List<ColorGroup>();
            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                {
                    clusters.Add(new ColorGroup(colors[row, column], (row * size) + column));
                }
            }

            var largestMerge = 0.0;
            while (clusters.Count > regionCount)
            {
                var bestI = 0;
                var bestJ = 1;
                var bestDistance = double.MaxValue;
                for (var i = 0; i < clusters.Count; i++)
                {
                    for (var j = i + 1; j < clusters.Count; j++)
                    {
                        var distance = clusters[i].Centroid.DistanceTo(clusters[j].Centroid);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            bestI = i;
                            bestJ = j;
                        }
                    }
                }

                largestMerge = Math.Max(largestMerge, bestDistance);
                clusters[bestI] = clusters[bestI].Merge(clusters[bestJ]);
                clusters.RemoveAt(bestJ);
            }

            var warnings = new List<string>();
            if (largestMerge > MergeWarningDistance)
            {
                warnings.Add("Some cells were grouped with a noticeably different color. Check the regions before solving.");
            }

            var closest = double.MaxValue;
            for (var i = 0; i < clusters.Count; i++)
            {
                for (var j = i + 1; j < clusters.Count; j++)
                {
                    closest = Math.Min(closest, clusters[i].Centroid.DistanceTo(clusters[j].Centroid));
                }
            }

            if (closest < SimilarColorDistance)
            {
                warnings.Add("Two regions have very similar colors and may have been mixed up. Check the regions before solving.");
            }

            var clusterOfCell = new int[size * size];
            for (var c = 0; c < clusters.Count; c++)
            {
                foreach (var cell in clusters[c].Cells)
                {
                    clusterOfCell[cell] = c;
                }
            }

            var renumber = new Dictionary<int, int>();
            var regions = new int[size][];
            for (var row = 0; row < size; row++)
            {
                regions[row] = new int[size];
                for (var column = 0; column < size; column++)
                {
                    var cluster = clusterOfCell[row * size + column];
                    if (!renumber.TryGetValue(cluster, out var id))
                    {
                        id = renumber.Count;
                        renumber[cluster] = id;
                    }

                    regions[row][column] = id;
                }
            }

            return (regions, warnings);
        }

        private static byte Median(List<byte> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }

        private sealed class ColorGroup
        {
            private readonly double _sumL;
            private readonly double _sumA;
            private readonly double _sumB;

            public ColorGroup(LabColor color, int cell)
                : this(color.L, color.A, color.B, new List<int> { cell })
            {
            }

            private ColorGroup(double sumL, double sumA, double sumB, List<int> cells)
            {
                _sumL = sumL;
                _sumA = sumA;
                _sumB = sumB;
                Cells = cells;
                Centroid = new LabColor(sumL / cells.Count, sumA / cells.Count, sumB / cells.Count);
            }

            public List<int> Cells { get; }

            public LabColor Centroid { get; }

            public ColorGroup Merge(ColorGroup other) =>
                new(_sumL + other._sumL, _sumA + other._sumA, _sumB + other._sumB, Cells.Concat(other.Cells).ToList());
        }
    }
}
