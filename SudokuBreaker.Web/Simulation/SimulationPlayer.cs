using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Simulation
{
	public enum SimulationDetail
	{
		AllChecks,
		DecisionsOnly
	}

	/// <summary>
	/// Playback state for a solver trace: which steps are shown, where playback is, and the board at that point
	/// (cats and path in <see cref="Path"/>, crosses in <see cref="Map"/>).
	/// </summary>
	public sealed class SimulationPlayer
	{
		public const double MinStepsPerSecond = 1;
		public const double MaxStepsPerSecond = 5000;
		public const double DefaultStepsPerSecond = 10;
		public const double LearningStepsPerSecond = 2;

		private readonly SolverTraceResponse _trace;
		private readonly SearchStatistics[] _statistics;
		private int[] _visible = Array.Empty<int>();
		private int _applied;
		private double _pendingSteps;
		private double _stepsPerSecond = DefaultStepsPerSecond;

		/// <summary>
		/// Creates a player for <paramref name="trace"/>. <paramref name="regions"/> and <paramref name="marks"/> describe the puzzle;
		/// given cats in <paramref name="marks"/> start on the board, crossed cells stay crossed.
		/// </summary>
		public SimulationPlayer(SolverTraceResponse trace, int[][]? regions = null, IEnumerable<PlacedMark>? marks = null)
		{
			ArgumentNullException.ThrowIfNull(trace);

			_trace = trace;
			var placed = marks?.ToArray() ?? Array.Empty<PlacedMark>();
			Path = new SearchPath(placed.Where(m => m.Mark == CellMark.Cat).Select(m => new CellPosition(m.Row, m.Column)));
			Map = new ExclusionMap(
				regions ?? Enumerable.Range(0, trace.Size).Select(row => Enumerable.Repeat(row, trace.Size).ToArray()).ToArray(),
				placed.Where(m => m.Mark == CellMark.Crossed).Select(m => new CellPosition(m.Row, m.Column)));
			_statistics = SearchStatistics.RunningTotals(trace.Steps);
			SetDetail(SimulationDetail.AllChecks);
		}

		public int Size => _trace.Size;

		public SimulationDetail Detail { get; private set; }

		/// <summary>
		/// Cats, numbered path and abandoned attempts at the current point.
		/// </summary>
		public SearchPath Path { get; }

		/// <summary>
		/// Crossed cells at the current point.
		/// </summary>
		public ExclusionMap Map { get; }

		/// <summary>
		/// Work done by the solver up to the current point, hidden steps included.
		/// </summary>
		public SearchStatistics Statistics => _statistics[_applied];

		/// <summary>
		/// Number of visible steps applied to the board, from 0 to <see cref="Count"/>.
		/// </summary>
		public int Position { get; private set; }

		/// <summary>
		/// Number of steps shown at the current <see cref="Detail"/> level.
		/// </summary>
		public int Count => _visible.Length;

		public bool IsPlaying { get; private set; }

		/// <summary>
		/// When true, playback pauses after every placement, backtrack and dead end.
		/// </summary>
		public bool IsLearningMode { get; set; }

		public bool IsAtStart => Position == 0;

		public bool IsAtEnd => Position == Count;

		public bool IsRegenerated => _trace.IsRegenerated;

		public double StepsPerSecond
		{
			get => _stepsPerSecond;
			set => _stepsPerSecond = Math.Clamp(value, MinStepsPerSecond, MaxStepsPerSecond);
		}

		/// <summary>
		/// The step applied last, or null at the start.
		/// </summary>
		public SolverStepResponse? Current => Position == 0 ? null : _trace.Steps[_visible[Position - 1]];

		/// <summary>
		/// The cat that blocks the current rejection, or null when the current step is not a rejection by a cat.
		/// </summary>
		public CellPosition? CurrentBlocker =>
			Current is { Kind: SolverStepKind.Rejected, Reason: { } reason } step
				? Map.FindBlocker(new CellPosition(step.Row, step.Column), reason, Path.Cats)
				: null;

		/// <summary>
		/// The cells controlled by <see cref="CurrentBlocker"/> for the current rejection reason.
		/// </summary>
		public IReadOnlySet<CellPosition> CurrentBlockerZone =>
			CurrentBlocker is { } blocker && Current?.Reason is { } reason
				? Map.ZoneOf(blocker, reason)
				: new HashSet<CellPosition>();

		public IReadOnlyCollection<CellPosition> Cats => Path.Cats;

		/// <summary>
		/// Shown once playback reaches the end of a truncated trace.
		/// </summary>
		public string? TruncationMessage =>
			_trace.IsTruncated && IsAtEnd
				? $"The recording stops here: only the first {_trace.Steps.Count:N0} of {_trace.TotalSteps:N0} solver steps were kept."
				: null;

		public bool IsCat(int row, int column) => Path.IsCat(new CellPosition(row, column));

		public bool IsGiven(int row, int column) => Path.IsGiven(new CellPosition(row, column));

		/// <summary>
		/// Switches the detail level and keeps the board at the same point of the search.
		/// </summary>
		public void SetDetail(SimulationDetail detail)
		{
			var originalIndex = Position == 0 ? -1 : _visible[Position - 1];

			Detail = detail;
			_visible = Enumerable.Range(0, _trace.Steps.Count)
				.Where(i => detail == SimulationDetail.AllChecks || IsDecision(_trace.Steps[i].Kind))
				.ToArray();

			SeekTo(VisibleCountUpTo(originalIndex));
		}

		public void Play()
		{
			if (IsAtEnd)
			{
				SeekTo(0);
			}

			_pendingSteps = 0;
			IsPlaying = Count > 0;
		}

		public void Pause() => IsPlaying = false;

		/// <summary>
		/// Advances playback by the steps due after <paramref name="elapsed"/>. Several steps are applied at once at high speed.
		/// In learning mode playback pauses after a placement, backtrack or dead end.
		/// </summary>
		/// <returns>True while playback continues.</returns>
		public bool Tick(TimeSpan elapsed)
		{
			if (!IsPlaying)
			{
				return false;
			}

			_pendingSteps += elapsed.TotalSeconds * StepsPerSecond;
			var due = (int)Math.Min(_pendingSteps, Count - Position);
			_pendingSteps -= due;

			for (var i = 0; i < due; i++)
			{
				SeekTo(Position + 1);
				if (IsLearningMode && IsKeyEvent(Current!.Kind))
				{
					_pendingSteps = 0;
					IsPlaying = false;
					return false;
				}
			}

			if (IsAtEnd)
			{
				IsPlaying = false;
			}

			return IsPlaying;
		}

		public void StepForward() => SeekTo(Position + 1);

		public void StepBack() => SeekTo(Position - 1);

		/// <summary>
		/// Moves to just after the step at <paramref name="stepIndex"/> of the full trace, for example a placement on the path.
		/// </summary>
		public void SeekToStep(int stepIndex) => SeekTo(VisibleCountUpTo(stepIndex));

		/// <summary>
		/// Moves to <paramref name="position"/> (clamped), applying or undoing steps on the way.
		/// </summary>
		public void SeekTo(int position)
		{
			Position = Math.Clamp(position, 0, Count);
			var target = Position == 0 ? 0 : _visible[Position - 1] + 1;

			while (_applied < target)
			{
				var step = _trace.Steps[_applied];
				Map.Apply(step, Path.Cats);
				Path.Apply(step, _applied);
				_applied++;
			}

			while (_applied > target)
			{
				_applied--;
				Path.Undo();
				Map.Undo();
			}
		}

		private int VisibleCountUpTo(int stepIndex)
		{
			var count = 0;
			while (count < _visible.Length && _visible[count] <= stepIndex)
			{
				count++;
			}

			return count;
		}

		private static bool IsDecision(SolverStepKind kind) =>
			kind is SolverStepKind.Given or SolverStepKind.Placed or SolverStepKind.Backtracked or SolverStepKind.DeadEnd;

		private static bool IsKeyEvent(SolverStepKind kind) =>
			kind is SolverStepKind.Placed or SolverStepKind.Backtracked or SolverStepKind.DeadEnd;
	}
}
