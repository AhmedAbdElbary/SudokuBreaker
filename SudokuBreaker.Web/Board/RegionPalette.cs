namespace SudokuBreaker.Web.Board
{
    /// <summary>
    /// Colors used to draw regions; index = palette region id.
    /// </summary>
    public static class RegionPalette
    {
        private static readonly (string Name, string Color)[] Entries =
        {
            ("Purple", "#9b7ad8"),
            ("Yellow", "#e5bc4b"),
            ("Coral", "#d87373"),
            ("Pink", "#ea86b6"),
            ("Green", "#aed992"),
            ("Orange", "#fcaa6c"),
            ("Sky", "#a7bfd9"),
            ("Blue", "#5d78b4"),
            ("Teal", "#4ab7b3"),
            ("Blush", "#f8b4d0"),
            ("Lavender", "#c9b6ea"),
            ("Sand", "#d9b99b"),
        };

        public static int Count => Entries.Length;

        public static string ColorOf(int region) => Entries[Normalize(region)].Color;

        public static string NameOf(int region) => Entries[Normalize(region)].Name;

        /// <summary>
        /// CSS value that reads the region color from the theme (<c>--sb-region-N</c> in app.css) with a hex fallback.
        /// </summary>
        public static string CssColorOf(int region)
        {
            var index = Normalize(region);
            return $"var(--sb-region-{index}, {Entries[index].Color})";
        }

        private static int Normalize(int region) => ((region % Count) + Count) % Count;
    }
}
