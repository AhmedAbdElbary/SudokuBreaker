using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.Domain.Models.Tracing
{
    /// <summary>
    /// One recorded action of a solver on a cell.
    /// </summary>
    public readonly record struct SolverStep
    {
        public SolverStep(SolverStepKind kind, CellPosition cell, RejectionReason reason = RejectionReason.None)
        {
            if (!Enum.IsDefined(kind))
            {
                throw new DomainException($"Unknown solver step kind {(int)kind} at {cell}.");
            }

            if (!Enum.IsDefined(reason))
            {
                throw new DomainException($"Unknown rejection reason {(int)reason} at {cell}.");
            }

            if ((kind == SolverStepKind.Rejected) != (reason != RejectionReason.None))
            {
                throw new DomainException($"Only rejected steps carry a reason, but step {kind} at {cell} had '{reason}'.");
            }

            Kind = kind;
            Cell = cell;
            Reason = reason;
        }

        public SolverStepKind Kind { get; }

        public CellPosition Cell { get; }

        /// <summary>
        /// Why the cell was rejected; <see cref="RejectionReason.None"/> for every other kind.
        /// </summary>
        public RejectionReason Reason { get; }

        public static SolverStep Given(CellPosition cell) => new SolverStep(SolverStepKind.Given, cell);

        public static SolverStep Candidate(CellPosition cell) => new SolverStep(SolverStepKind.Candidate, cell);

        public static SolverStep Rejected(CellPosition cell, RejectionReason reason) =>
            new SolverStep(SolverStepKind.Rejected, cell, reason);

        public static SolverStep Placed(CellPosition cell) => new SolverStep(SolverStepKind.Placed, cell);

        public static SolverStep Backtracked(CellPosition cell) => new SolverStep(SolverStepKind.Backtracked, cell);

        public static SolverStep DeadEnd(CellPosition cell) => new SolverStep(SolverStepKind.DeadEnd, cell);
    }
}
