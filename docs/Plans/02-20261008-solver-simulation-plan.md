# 🎯 Solver simulation (animated algorithm trace)

## Understanding
Record every check a solver makes (candidate accepted, rejected with a reason, placements, backtracks, dead ends) and replay those steps as an animation. A "Simulate" link on History cards and on the Puzzle details page opens `/puzzles/{id}/simulate`. The page has play/pause, speed, step forward/back, a progress scrubber and a detail toggle. Layer rules (Domain ← Application ← Infrastructure ← API; Web over HTTP only) and SOLID are respected.

## Decisions (confirmed by user)
- `IMeowBreakerSolver.IsDeterministic`. Both current solvers are deterministic, so their traces are **never stored**. `GET /api/puzzles/{id}/trace` regenerates them on demand.
- Traces are stored **only for non-deterministic solvers**. The single real solve records the steps, the `Puzzle` is saved as today, and the trace is enqueued to the Application port `ITraceWriteQueue`. Infrastructure implements it with a `Channel` plus a `BackgroundService` that writes to the `PuzzleTraces` table.
- When a stored trace is missing, the trace is regenerated and returned with `IsRegenerated = true`.
- Granularity: every check, including the rejection reason (Row, Column, Region, Touching, Crossed). The cap is 100,000 steps; beyond it the trace is flagged `IsTruncated` and carries the real `TotalSteps`.
- `SolverTrace` is a separate aggregate (`ISolverTraceRepository`). `Puzzle` and `BoardFingerprint` stay unchanged.
- Player: a Blazor timer with the logic in a testable `SimulationPlayer`, a detail toggle (All checks / Decisions only), and batched steps at high speed. When a trace is truncated, playback stops at the last step and shows a message.
- The cat SVG is extracted into a shared `CatIcon` component.

## Risks & Open Questions
- Nothing uses the storage/background path yet; it is covered by unit tests with a fake non-deterministic solver.
- Queued writes are lost on shutdown. This is acceptable because the trace can always be regenerated (flagged `IsRegenerated`).

## Steps
Status: **all steps completed.** Full build 0 errors (only the known ImageSharp NU1902/NU1903 audit warnings); 217/217 tests passing (Domain 101, Application 52, Web 40, Infrastructure 24).

1. Save this plan
2. Add Domain tracing types (step kinds, reasons, step, recorders)
3. Add Domain SolverTrace aggregate, ITraceableMeowBreakerSolver, IsDeterministic and ISolverTraceRepository
4. Emit steps in both solvers
5. Domain tests
6. Application SolverTraceGenerator, DTOs/mapper, ITraceWriteQueue port
7. SolvePuzzleHandler: record and enqueue traces for non-deterministic solvers
8. GetPuzzleTraceQuery/Handler and DI
9. Application tests
10. Infrastructure configuration, repository, Channel queue, BackgroundService, migration
11. Infrastructure tests
12. API trace endpoint
13. Web models and client GetTraceAsync with tests
14. Web SimulationPlayer with tests
15. CatIcon, SimulationBoard and Simulate page
16. Simulate links on History and PuzzleDetails
17. Docs
18. Build and test
