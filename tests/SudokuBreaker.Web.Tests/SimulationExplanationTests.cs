using SudokuBreaker.Web.Api;
using SudokuBreaker.Web.Simulation;

namespace SudokuBreaker.Web.Tests
{
    public class SimulationExplanationTests
    {
        private static readonly int[][] Regions =
        {
            new[] { 0, 0, 1, 1, 1 },
            new[] { 0, 0, 1, 1, 1 },
            new[] { 2, 2, 2, 3, 3 },
            new[] { 2, 2, 4, 3, 3 },
            new[] { 4, 4, 4, 4, 3 },
        };

        private static readonly SolverStepResponse[] Steps =
        {
            new(SolverStepKind.Given, 0, 0),
            new(SolverStepKind.Rejected, 1, 1, RejectionReason.Touching),
            new(SolverStepKind.Candidate, 1, 2),
            new(SolverStepKind.Placed, 1, 2),
            new(SolverStepKind.Rejected, 2, 3, RejectionReason.Touching),
            new(SolverStepKind.DeadEnd, 2, 0),
            new(SolverStepKind.Backtracked, 1, 2),
            new(SolverStepKind.Placed, 1, 3),
        };

        [Fact]
        public void Search_path_numbers_placements_and_remembers_abandoned_attempts()
        {
            var path = new SearchPath(Array.Empty<CellPosition>());

            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 0, 1), 0);
            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 2, 3), 1);
            Assert.Equal(2, path.Depth);
            Assert.Equal(2, path.NumberOf(new CellPosition(2, 3)));

            path.Apply(new SolverStepResponse(SolverStepKind.Backtracked, 2, 3), 2);
            Assert.Equal(1, path.Depth);
            Assert.True(path.IsTriedHere(new CellPosition(2, 3)));
            Assert.False(path.IsCat(new CellPosition(2, 3)));

            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 2, 4), 3);
            Assert.Empty(path.TriedHere);
            Assert.Equal(2, path.NumberOf(new CellPosition(2, 4)));
        }

        [Fact]
        public void Search_path_undo_restores_the_previous_state_exactly()
        {
            var path = new SearchPath(Array.Empty<CellPosition>());
            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 0, 1), 0);
            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 2, 3), 1);
            path.Apply(new SolverStepResponse(SolverStepKind.Backtracked, 2, 3), 2);
            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 2, 4), 3);

            path.Undo();
            Assert.True(path.IsTriedHere(new CellPosition(2, 3)));
            path.Undo();
            Assert.Equal(2, path.Depth);
            Assert.True(path.IsCat(new CellPosition(2, 3)));
            Assert.Empty(path.TriedHere);
            path.Undo();
            path.Undo();
            Assert.Equal(0, path.Depth);
            Assert.Empty(path.Cats);
        }

        [Fact]
        public void Search_path_keeps_givens_off_the_numbered_path()
        {
            var given = new CellPosition(0, 0);
            var path = new SearchPath(new[] { given });

            path.Apply(new SolverStepResponse(SolverStepKind.Placed, 0, 0), 0);
            path.Apply(new SolverStepResponse(SolverStepKind.Backtracked, 0, 0), 1);

            Assert.True(path.IsGiven(given));
            Assert.True(path.IsCat(given));
            Assert.Equal(0, path.Depth);
            Assert.Null(path.NumberOf(given));
        }

        [Fact]
        public void Exclusion_map_explains_faint_crosses_by_the_first_matching_rule()
        {
            var map = new ExclusionMap(Regions, Array.Empty<CellPosition>());
            var cats = new[] { new CellPosition(0, 0) };

            Assert.Equal(RejectionReason.Row, map.CrossAt(new CellPosition(0, 3), cats)!.Reason);
            Assert.Equal(RejectionReason.Column, map.CrossAt(new CellPosition(3, 0), cats)!.Reason);
            Assert.Equal(RejectionReason.Region, map.CrossAt(new CellPosition(1, 1), cats)!.Reason);
            Assert.Null(map.CrossAt(new CellPosition(2, 2), cats));
            Assert.Null(map.CrossAt(new CellPosition(0, 0), cats));

            var cross = map.CrossAt(new CellPosition(0, 3), cats)!;
            Assert.False(cross.IsChecked);
            Assert.Equal(new CellPosition(0, 0), cross.Blocker);
        }

        [Fact]
        public void Exclusion_map_shows_cells_crossed_on_the_puzzle()
        {
            var map = new ExclusionMap(Regions, new[] { new CellPosition(4, 4) });

            var cross = map.CrossAt(new CellPosition(4, 4), Array.Empty<CellPosition>());

            Assert.Equal(RejectionReason.Crossed, cross!.Reason);
            Assert.Null(cross.Blocker);
        }

        [Fact]
        public void Exclusion_map_keeps_rejected_cells_until_their_blocking_cat_is_removed()
        {
            var map = new ExclusionMap(Regions, Array.Empty<CellPosition>());
            var blocker = new CellPosition(1, 2);
            var cell = new CellPosition(2, 3);
            var cats = new[] { blocker };

            map.Apply(new SolverStepResponse(SolverStepKind.Rejected, 2, 3, RejectionReason.Touching), cats);
            var cross = map.CrossAt(cell, cats)!;
            Assert.True(cross.IsChecked);
            Assert.Equal(blocker, cross.Blocker);

            map.Apply(new SolverStepResponse(SolverStepKind.Backtracked, 1, 2), cats);
            Assert.Null(map.CrossAt(cell, Array.Empty<CellPosition>()));

            map.Undo();
            Assert.True(map.CrossAt(cell, cats)!.IsChecked);
            map.Undo();
            Assert.False(map.CrossAt(cell, cats)!.IsChecked);
        }

        [Fact]
        public void Exclusion_map_zone_of_a_touching_cat_is_its_neighbors()
        {
            var map = new ExclusionMap(Regions, Array.Empty<CellPosition>());

            var zone = map.ZoneOf(new CellPosition(0, 0), RejectionReason.Touching);

            Assert.Equal(3, zone.Count);
            Assert.Contains(new CellPosition(1, 1), zone);
            Assert.DoesNotContain(new CellPosition(0, 0), zone);
        }

        [Fact]
        public void Narrator_names_the_blocking_cat_of_a_rejection()
        {
            var player = CreatePlayer();
            player.SeekTo(5);

            var text = StepNarrator.Describe(player.Current, player.Path, player.Map);

            Assert.Contains("R3C4 rejected", text);
            Assert.Contains("cat #1 at R2C3", text);
        }

        [Fact]
        public void Narrator_tooltip_tells_checked_crosses_from_calculated_ones()
        {
            var player = CreatePlayer();
            player.SeekTo(5);

            var checkedCross = player.Map.CrossAt(new CellPosition(2, 3), player.Path.Cats)!;
            var faintCross = player.Map.CrossAt(new CellPosition(1, 4), player.Path.Cats)!;

            Assert.StartsWith("R3C4 · Checked by the solver", StepNarrator.Tooltip(checkedCross, player.Path, player.Map));
            Assert.Contains("Ruled out: its row already has a cat", StepNarrator.Tooltip(faintCross, player.Path, player.Map));
        }

        [Fact]
        public void Player_starts_with_given_cats_from_the_puzzle_marks()
        {
            var trace = new SolverTraceResponse(Guid.NewGuid(), 5, 1, false, false, new[] { new SolverStepResponse(SolverStepKind.Placed, 1, 3) });
            var marks = new[] { new PlacedMark(4, 0, CellMark.Cat), new PlacedMark(4, 4, CellMark.Crossed) };

            var player = new SimulationPlayer(trace, Regions, marks);

            Assert.True(player.IsGiven(4, 0));
            Assert.Equal(RejectionReason.Crossed, player.Map.CrossAt(new CellPosition(4, 4), player.Cats)!.Reason);
            player.SeekTo(player.Count);
            player.SeekTo(0);
            Assert.True(player.IsCat(4, 0));
        }

        [Fact]
        public void Player_reports_the_blocker_and_its_zone_for_the_current_rejection()
        {
            var player = CreatePlayer();

            player.SeekTo(5);

            Assert.Equal(new CellPosition(1, 2), player.CurrentBlocker);
            Assert.Contains(new CellPosition(2, 3), player.CurrentBlockerZone);
            player.StepForward();
            Assert.Null(player.CurrentBlocker);
            Assert.Empty(player.CurrentBlockerZone);
        }

        [Fact]
        public void Player_statistics_count_hidden_steps_too()
        {
            var player = CreatePlayer();
            player.SetDetail(SimulationDetail.DecisionsOnly);

            player.SeekTo(player.Count);

            Assert.Equal(new SearchStatistics(2, 2, 1, 1), player.Statistics);
            player.SeekTo(0);
            Assert.Equal(default, player.Statistics);
        }

        [Fact]
        public void Player_backtracking_moves_the_cat_to_the_abandoned_attempts()
        {
            var player = CreatePlayer();

            player.SeekTo(7);

            Assert.Equal(0, player.Path.Depth);
            Assert.Contains(new CellPosition(1, 2), player.Path.TriedHere);
            Assert.False(player.Map.CrossAt(new CellPosition(2, 3), player.Cats)?.IsChecked ?? false);
        }

        [Fact]
        public void Learning_mode_pauses_after_each_key_event()
        {
            var player = CreatePlayer();
            player.IsLearningMode = true;
            player.StepsPerSecond = SimulationPlayer.MaxStepsPerSecond;

            player.Play();
            Assert.False(player.Tick(TimeSpan.FromSeconds(1)));
            Assert.Equal(SolverStepKind.Placed, player.Current!.Kind);
            Assert.Equal(4, player.Position);

            player.Play();
            player.Tick(TimeSpan.FromSeconds(1));
            Assert.Equal(SolverStepKind.DeadEnd, player.Current!.Kind);
            Assert.False(player.IsPlaying);
        }

        [Fact]
        public void Seeking_to_a_path_step_shows_the_board_right_after_that_placement()
        {
            var player = CreatePlayer();
            player.SeekTo(player.Count);
            var entry = player.Path.Entries.Single();

            player.SeekToStep(3);

            Assert.Equal(4, player.Position);
            Assert.True(player.IsCat(1, 2));
            Assert.Equal(7, entry.StepIndex);
        }

        private static SimulationPlayer CreatePlayer() =>
            new(new SolverTraceResponse(Guid.NewGuid(), 5, Steps.Length, false, false, Steps), Regions);
    }
}
