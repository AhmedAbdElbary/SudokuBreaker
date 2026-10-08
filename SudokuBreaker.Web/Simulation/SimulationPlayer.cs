using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Simulation
{
    public enum SimulationDetail
    {
        AllChecks,
        DecisionsOnly
    }

    /// <summary>
    /// Playback state for a solver trace: which steps are shown, where playback is, and which cats are on the board.
    /// </summary>
    public sealed class SimulationPlayer
    {
        public const double MinStepsPerSecond = 1;
        public const double MaxStepsPerSecond = 5000;
        public const double DefaultStepsPerSecond = 10;

        private readonly SolverTraceResponse _trace;
        private readonly HashSet<CellPosition> _cats = new();
        private readonly HashSet<CellPosition> _givens = new();
        private int[] _visible = Array.Empty<int>();
        private double _pendingSteps;
        private double _stepsPerSecond = DefaultStepsPerSecond;

        public SimulationPlayer(SolverTraceResponse trace)
        {
            ArgumentNullException.ThrowIfNull(trace);

            _trace = trace;
            SetDetail(SimulationDetail.AllChecks);
        }

        public int Size => _trace.Size;

        public SimulationDetail Detail { get; private set; }

        /// <summary>
        /// Number of visible steps applied to the board, from 0 to <see cref="Count"/>.
        /// </summary>
        public int Position { get; private set; }

        /// <summary>
        /// Number of steps shown at the current <see cref="Detail"/> level.
        /// </summary>
        public int Count => _visible.Length;

        public bool IsPlaying { get; private set; }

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

        public IReadOnlyCollection<CellPosition> Cats => _cats;

        /// <summary>
        /// Shown once playback reaches the end of a truncated trace.
        /// </summary>
        public string? TruncationMessage =>
            _trace.IsTruncated && IsAtEnd
                ? $"The recording stops here: only the first {_trace.Steps.Count:N0} of {_trace.TotalSteps:N0} solver steps were kept."
                : null;

        public bool IsCat(int row, int column) => _cats.Contains(new CellPosition(row, column));

        public bool IsGiven(int row, int column) => _givens.Contains(new CellPosition(row, column));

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

            var position = 0;
            while (position < _visible.Length && _visible[position] <= originalIndex)
            {
                position++;
            }

            Position = position;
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
            SeekTo(Position + due);

            if (IsAtEnd)
            {
                IsPlaying = false;
            }

            return IsPlaying;
        }

        public void StepForward() => SeekTo(Position + 1);

        public void StepBack() => SeekTo(Position - 1);

        /// <summary>
        /// Moves to <paramref name="position"/> (clamped), applying or undoing steps on the way.
        /// </summary>
        public void SeekTo(int position)
        {
            position = Math.Clamp(position, 0, Count);
            while (Position < position)
            {
                Apply(_trace.Steps[_visible[Position]]);
                Position++;
            }

            while (Position > position)
            {
                Position--;
                Undo(_trace.Steps[_visible[Position]]);
            }
        }

        private void Apply(SolverStepResponse step)
        {
            var cell = new CellPosition(step.Row, step.Column);
            switch (step.Kind)
            {
                case SolverStepKind.Given:
                    _givens.Add(cell);
                    _cats.Add(cell);
                    break;
                case SolverStepKind.Placed:
                    _cats.Add(cell);
                    break;
                case SolverStepKind.Backtracked:
                    _cats.Remove(cell);
                    break;
            }
        }

        private void Undo(SolverStepResponse step)
        {
            var cell = new CellPosition(step.Row, step.Column);
            switch (step.Kind)
            {
                case SolverStepKind.Given:
                    _givens.Remove(cell);
                    _cats.Remove(cell);
                    break;
                case SolverStepKind.Placed:
                    _cats.Remove(cell);
                    break;
                case SolverStepKind.Backtracked:
                    _cats.Add(cell);
                    break;
            }
        }

        private static bool IsDecision(SolverStepKind kind) =>
            kind is SolverStepKind.Given or SolverStepKind.Placed or SolverStepKind.Backtracked or SolverStepKind.DeadEnd;
    }
}
