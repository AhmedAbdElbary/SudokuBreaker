using SudokuBreaker.Web.Api;
using SudokuBreaker.Web.Simulation;

namespace SudokuBreaker.Web.Tests
{
    public class SimulationPlayerTests
    {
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
        public void A_new_player_starts_on_an_empty_board()
        {
            var player = CreatePlayer();

            Assert.Equal(0, player.Position);
            Assert.Equal(Steps.Length, player.Count);
            Assert.Null(player.Current);
            Assert.Empty(player.Cats);
            Assert.False(player.IsPlaying);
        }

        [Fact]
        public void Stepping_forward_places_givens_and_cats_and_backtracking_removes_them()
        {
            var player = CreatePlayer();

            player.SeekTo(4);
            Assert.True(player.IsGiven(0, 0));
            Assert.True(player.IsCat(1, 2));
            Assert.Equal(SolverStepKind.Placed, player.Current!.Kind);

            player.SeekTo(7);
            Assert.False(player.IsCat(1, 2));

            player.StepForward();
            Assert.True(player.IsAtEnd);
            Assert.Equal(new[] { new CellPosition(0, 0), new CellPosition(1, 3) }, player.Cats.OrderBy(c => c.Column));
        }

        [Fact]
        public void Stepping_back_undoes_each_step_exactly()
        {
            var player = CreatePlayer();
            player.SeekTo(player.Count);

            player.StepBack();
            Assert.False(player.IsCat(1, 3));
            player.StepBack();
            Assert.True(player.IsCat(1, 2));

            player.SeekTo(0);
            Assert.Empty(player.Cats);
            Assert.False(player.IsGiven(0, 0));
        }

        [Fact]
        public void Seeking_is_clamped_to_the_trace()
        {
            var player = CreatePlayer();

            player.SeekTo(-5);
            Assert.True(player.IsAtStart);
            player.SeekTo(1_000);
            Assert.True(player.IsAtEnd);
            player.StepForward();
            Assert.Equal(player.Count, player.Position);
        }

        [Fact]
        public void Decisions_only_hides_candidates_and_rejections()
        {
            var player = CreatePlayer();

            player.SetDetail(SimulationDetail.DecisionsOnly);

            Assert.Equal(5, player.Count);
            player.SeekTo(player.Count);
            Assert.Equal(SolverStepKind.Placed, player.Current!.Kind);
            Assert.True(player.IsCat(1, 3));
        }

        [Fact]
        public void Switching_detail_keeps_the_board_at_the_same_point_of_the_search()
        {
            var player = CreatePlayer();
            player.SeekTo(5);

            player.SetDetail(SimulationDetail.DecisionsOnly);
            Assert.Equal(2, player.Position);
            Assert.True(player.IsCat(1, 2));

            player.SetDetail(SimulationDetail.AllChecks);
            Assert.Equal(4, player.Position);
            Assert.True(player.IsCat(1, 2));
        }

        [Fact]
        public void Ticks_advance_by_speed_and_carry_fractional_steps()
        {
            var player = CreatePlayer();
            player.StepsPerSecond = 10;
            player.Play();

            Assert.True(player.Tick(TimeSpan.FromMilliseconds(150)));
            Assert.Equal(1, player.Position);
            Assert.True(player.Tick(TimeSpan.FromMilliseconds(50)));
            Assert.Equal(2, player.Position);
        }

        [Fact]
        public void High_speed_applies_several_steps_per_tick_and_stops_at_the_end()
        {
            var player = CreatePlayer();
            player.StepsPerSecond = SimulationPlayer.MaxStepsPerSecond;
            player.Play();

            Assert.False(player.Tick(TimeSpan.FromMilliseconds(50)));
            Assert.True(player.IsAtEnd);
            Assert.False(player.IsPlaying);
        }

        [Fact]
        public void Ticks_do_nothing_while_paused()
        {
            var player = CreatePlayer();
            player.Play();
            player.Pause();

            Assert.False(player.Tick(TimeSpan.FromSeconds(10)));
            Assert.Equal(0, player.Position);
        }

        [Fact]
        public void Playing_at_the_end_restarts_from_the_beginning()
        {
            var player = CreatePlayer();
            player.SeekTo(player.Count);

            player.Play();

            Assert.True(player.IsAtStart);
            Assert.True(player.IsPlaying);
        }

        [Fact]
        public void Speed_is_clamped()
        {
            var player = CreatePlayer();

            player.StepsPerSecond = 0;
            Assert.Equal(SimulationPlayer.MinStepsPerSecond, player.StepsPerSecond);
            player.StepsPerSecond = 1e9;
            Assert.Equal(SimulationPlayer.MaxStepsPerSecond, player.StepsPerSecond);
        }

        [Fact]
        public void A_truncated_trace_shows_a_message_only_at_the_end()
        {
            var player = CreatePlayer(totalSteps: 250_000, truncated: true);

            Assert.Null(player.TruncationMessage);
            player.SeekTo(player.Count);

            Assert.Contains("250", player.TruncationMessage);
        }

        [Fact]
        public void A_complete_trace_never_shows_a_truncation_message()
        {
            var player = CreatePlayer();
            player.SeekTo(player.Count);

            Assert.Null(player.TruncationMessage);
        }

        private static SimulationPlayer CreatePlayer(long? totalSteps = null, bool truncated = false) =>
            new(new SolverTraceResponse(Guid.NewGuid(), 5, totalSteps ?? Steps.Length, truncated, false, Steps));
    }
}
