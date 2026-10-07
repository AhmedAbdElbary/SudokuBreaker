using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace SudokuBreaker.Infrastructure.ImageProcessing
{
    /// <summary>
    /// Rectangle in analysis pixels; Right and Bottom are exclusive.
    /// </summary>
    internal readonly record struct PixelRect(int X, int Y, int Width, int Height)
    {
        public int Right => X + Width;

        public int Bottom => Y + Height;
    }

    /// <summary>
    /// Opaque RGB copy of an image with cheap per-pixel helpers. Transparent pixels are flattened onto white.
    /// </summary>
    internal sealed class Picture
    {
        private readonly byte[] _r;
        private readonly byte[] _g;
        private readonly byte[] _b;

        private Picture(int width, int height, byte[] r, byte[] g, byte[] b)
        {
            Width = width;
            Height = height;
            _r = r;
            _g = g;
            _b = b;
        }

        public int Width { get; }

        public int Height { get; }

        public static Picture From(Image<Rgba32> image)
        {
            var pixels = new Rgba32[image.Width * image.Height];
            image.CopyPixelDataTo(pixels);

            var r = new byte[pixels.Length];
            var g = new byte[pixels.Length];
            var b = new byte[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (p.A == 255)
                {
                    r[i] = p.R;
                    g[i] = p.G;
                    b[i] = p.B;
                }
                else
                {
                    r[i] = Flatten(p.R, p.A);
                    g[i] = Flatten(p.G, p.A);
                    b[i] = Flatten(p.B, p.A);
                }
            }

            return new Picture(image.Width, image.Height, r, g, b);
        }

        public byte R(int x, int y) => _r[(y * Width) + x];

        public byte G(int x, int y) => _g[(y * Width) + x];

        public byte B(int x, int y) => _b[(y * Width) + x];

        public double Luminance(int x, int y)
        {
            var i = (y * Width) + x;
            return Luma(_r[i], _g[i], _b[i]);
        }

        /// <summary>
        /// Largest channel difference between two pixels (0..255).
        /// </summary>
        public int Difference(int x1, int y1, int x2, int y2)
        {
            var i = (y1 * Width) + x1;
            var j = (y2 * Width) + x2;
            return Math.Max(Math.Abs(_r[i] - _r[j]), Math.Max(Math.Abs(_g[i] - _g[j]), Math.Abs(_b[i] - _b[j])));
        }

        public static double Luma(double r, double g, double b) => (0.299 * r) + (0.587 * g) + (0.114 * b);

        private static byte Flatten(byte channel, byte alpha) =>
            (byte)Math.Round(((channel * alpha) + (255 * (255 - alpha))) / 255.0);
    }

    /// <summary>
    /// CIE L*a*b* color (D65), used because Euclidean distance in Lab is close to perceived color difference.
    /// </summary>
    internal readonly record struct LabColor(double L, double A, double B)
    {
        public static LabColor FromRgb(double r, double g, double b)
        {
            var lr = ToLinear(r / 255.0);
            var lg = ToLinear(g / 255.0);
            var lb = ToLinear(b / 255.0);

            var x = ((0.4124564 * lr) + (0.3575761 * lg) + (0.1804375 * lb)) / 0.95047;
            var y = (0.2126729 * lr) + (0.7151522 * lg) + (0.0721750 * lb);
            var z = ((0.0193339 * lr) + (0.1191920 * lg) + (0.9503041 * lb)) / 1.08883;

            var fx = F(x);
            var fy = F(y);
            var fz = F(z);
            return new LabColor((116 * fy) - 16, 500 * (fx - fy), 200 * (fy - fz));
        }

        public double DistanceTo(LabColor other)
        {
            var dl = L - other.L;
            var da = A - other.A;
            var db = B - other.B;
            return Math.Sqrt((dl * dl) + (da * da) + (db * db));
        }

        private static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        private static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : (7.787 * t) + (16.0 / 116.0);
    }
}
