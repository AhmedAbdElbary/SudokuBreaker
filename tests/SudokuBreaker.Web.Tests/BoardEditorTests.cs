using SudokuBreaker.Web.Api;
using SudokuBreaker.Web.Board;

namespace SudokuBreaker.Web.Tests
{
    public class BoardEditorTests
    {
        [Fact]
        public void New_board_uses_one_region_per_row_and_is_valid()
        {
            var editor = new BoardEditor(6);

            Assert.Equal(6, editor.Size);
            Assert.Equal(3, editor.RegionAt(3, 5));
            Assert.Empty(editor.Validate());
        }

        [Theory]
        [InlineData(4)]
        [InlineData(13)]
        public void Reset_rejects_unsupported_sizes(int size)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardEditor(size));
        }

        [Fact]
        public void Painting_away_a_whole_region_reports_the_missing_color()
        {
            var editor = new BoardEditor(5) { Tool = EditorTool.Paint, SelectedRegion = 0 };

            for (var column = 0; column < 5; column++)
            {
                editor.Apply(4, column);
            }

            var error = Assert.Single(editor.Validate());
            Assert.Contains(RegionPalette.NameOf(4), error);
        }

        [Fact]
        public void Cat_tool_toggles_and_drag_does_not_toggle_marks()
        {
            var editor = new BoardEditor(5) { Tool = EditorTool.Cat };

            Assert.True(editor.Apply(1, 1));
            Assert.Equal(CellMark.Cat, editor.MarkAt(1, 1));
            Assert.False(editor.ApplyDrag(1, 2));
            Assert.Equal(CellMark.None, editor.MarkAt(1, 2));

            Assert.True(editor.Apply(1, 1));
            Assert.Equal(CellMark.None, editor.MarkAt(1, 1));
        }

        [Fact]
        public void Request_includes_marks_only_when_respected()
        {
            var editor = new BoardEditor(5) { Tool = EditorTool.Cross };
            editor.Apply(0, 0);

            var ignored = editor.ToRequest();
            Assert.False(ignored.RespectPlacedMarks);
            Assert.Null(ignored.Marks);

            editor.RespectPlacedMarks = true;
            var respected = editor.ToRequest();
            Assert.True(respected.RespectPlacedMarks);
            Assert.Equal(new PlacedMark(0, 0, CellMark.Crossed), Assert.Single(respected.Marks!));
            Assert.Equal(new[] { 2, 2, 2, 2, 2 }, respected.Regions[2]);
        }

        [Fact]
        public void Request_carries_the_selected_algorithm_or_null()
        {
            var editor = new BoardEditor(5);
            Assert.Null(editor.ToRequest().Algorithm);

            editor.Algorithm = " ";
            Assert.Null(editor.ToRequest().Algorithm);

            editor.Algorithm = "row-by-row";
            Assert.Equal("row-by-row", editor.ToRequest().Algorithm);
        }

        [Fact]
        public void Editing_clears_the_displayed_solution()
        {
            var editor = new BoardEditor(5);
            editor.ShowSolution(Puzzle(cats: new[] { new CellPosition(0, 0) }));
            Assert.True(editor.IsSolutionCat(0, 0));

            editor.SelectedRegion = 1;
            editor.Apply(0, 0);

            Assert.False(editor.IsSolutionCat(0, 0));
        }

        [Fact]
        public void Load_maps_arbitrary_region_ids_to_palette_indexes_and_restores_marks()
        {
            var regions = Enumerable.Range(0, 5)
                .Select(row => Enumerable.Repeat(100 + row * 7, 5).ToArray())
                .ToArray();
            var editor = new BoardEditor();

            editor.Load(regions, new[] { new PlacedMark(2, 3, CellMark.Cat), new PlacedMark(9, 9, CellMark.Cat) });

            Assert.Equal(5, editor.Size);
            Assert.Equal(0, editor.RegionAt(0, 0));
            Assert.Equal(4, editor.RegionAt(4, 4));
            Assert.Equal(CellMark.Cat, editor.MarkAt(2, 3));
            Assert.Empty(editor.Validate());
        }

        [Fact]
        public void Load_uses_screenshot_colors_until_the_board_is_reset()
        {
            var regions = Enumerable.Range(0, 5)
                .Select(row => Enumerable.Repeat(4 - row, 5).ToArray())
                .ToArray();
            var colors = new[] { "#000000", "#111111", "#222222", "#333333", "#444444" };
            var editor = new BoardEditor();

            editor.Load(regions, null, colors);

            Assert.Equal("#444444", editor.ColorOf(editor.RegionAt(0, 0)));
            Assert.Equal("#000000", editor.ColorOf(editor.RegionAt(4, 4)));
            Assert.Equal("Region 1", editor.NameOf(0));

            editor.Reset(5);

            Assert.Equal(RegionPalette.CssColorOf(0), editor.ColorOf(0));
            Assert.Equal(RegionPalette.NameOf(0), editor.NameOf(0));
        }

        [Fact]
        public void Load_falls_back_to_palette_for_missing_or_invalid_colors()
        {
            var regions = Enumerable.Range(0, 5)
                .Select(row => Enumerable.Repeat(row, 5).ToArray())
                .ToArray();
            var colors = new string?[] { "#abcdef", null, "red; background-image: url(x)", "#12345", "#ABCDEF" };
            var editor = new BoardEditor();

            editor.Load(regions, null, colors);

            Assert.Equal("#abcdef", editor.ColorOf(0));
            Assert.Equal(RegionPalette.CssColorOf(1), editor.ColorOf(1));
            Assert.Equal(RegionPalette.CssColorOf(2), editor.ColorOf(2));
            Assert.Equal(RegionPalette.CssColorOf(3), editor.ColorOf(3));
            Assert.Equal("#ABCDEF", editor.ColorOf(4));
        }

        [Fact]
        public void Load_rejects_non_square_input()
        {
            var editor = new BoardEditor();

            Assert.Throws<ArgumentException>(() => editor.Load(new[] { new[] { 0, 1 }, new[] { 0 } }));
        }

        [Fact]
        public void Conflicts_are_shown_and_cleared_by_edits()
        {
            var editor = new BoardEditor(5);
            editor.ShowConflicts(new[] { new CellPosition(1, 2) });
            Assert.True(editor.IsConflict(1, 2));

            editor.Tool = EditorTool.Cat;
            editor.Apply(3, 3);

            Assert.False(editor.IsConflict(1, 2));
        }

        [Fact]
        public void Showing_a_solution_bumps_the_version_so_the_reveal_replays()
        {
            var editor = new BoardEditor(5);
            Assert.False(editor.HasSolution);
            var before = editor.SolutionVersion;

            editor.ShowSolution(Puzzle(cats: new[] { new CellPosition(0, 0) }));
            editor.ShowSolution(Puzzle(cats: new[] { new CellPosition(0, 0) }));

            Assert.True(editor.HasSolution);
            Assert.Equal(before + 2, editor.SolutionVersion);
        }

        [Fact]
        public void Unsolvable_result_does_not_bump_the_version()
        {
            var editor = new BoardEditor(5);

            editor.ShowSolution(Puzzle(PuzzleResponse.UnsolvableStatus));

            Assert.False(editor.HasSolution);
            Assert.Equal(0, editor.SolutionVersion);
        }

        [Fact]
        public void Region_css_color_reads_the_theme_variable_with_a_fallback()
        {
            Assert.Equal($"var(--sb-region-3, {RegionPalette.ColorOf(3)})", RegionPalette.CssColorOf(3));
            Assert.Equal(RegionPalette.CssColorOf(0), RegionPalette.CssColorOf(RegionPalette.Count));
        }

        internal static PuzzleResponse Puzzle(
            string status = PuzzleResponse.SolvedStatus,
            IReadOnlyList<CellPosition>? cats = null) =>
            new(Guid.NewGuid(), new string('a', 64), status, "backtracking-mrv", 5,
                Enumerable.Range(0, 5).Select(row => Enumerable.Repeat(row, 5).ToArray()).ToArray(),
                Array.Empty<PlacedMark>(), cats ?? Array.Empty<CellPosition>(),
                DateTimeOffset.UnixEpoch, null, null, false);
    }
}
