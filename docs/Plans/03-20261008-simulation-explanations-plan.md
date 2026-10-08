# 🎯 Simulation explanations: crosses, path and learning mode

## Understanding
Make the simulation explain itself.
- **Faint crosses** show every cell ruled out by the cats currently on the board (row, column, region, touching), the way a player crosses cells out by hand.
- **Solid crosses** show cells the solver actually checked and rejected. A solid cross stays until the cat that caused it leaves the board.
- Every cross has a reason and a tooltip. The reason display is switchable: **Colors**, **Letters** (R/C/G/T) or **Plain**. A **Highlight blocking cat** switch outlines the cat that blocks the current rejection and the zone it controls.
- Path: numbered cats in placement order (givens marked as given), a clickable breadcrumb, counters (depth, attempts, rejections, backtracks, dead ends) and markers for attempts abandoned at the current level.
- Optional **learning mode**: slow speed and an automatic pause on each placement, backtrack and dead end, with a plain-language explanation.

## Decisions (confirmed by user)
- Crosses: both faint (calculated) and solid (actually rejected).
- Reasons: several display options for the user; tooltips in every case.
- Path features: numbered cats, breadcrumb (clickable), counters, abandoned-attempt markers.
- No explanation of MRV region choice.
- Learning mode is an option, not the default.
- Givens for the Row-by-row solver (which records no `Given` steps) come from the puzzle marks in the Web app. No backend change.

## Approach
Only `SudokuBreaker.Web` changes. Logic lives in unit-tested classes in `Simulation/`; Razor components only render.
- `SearchPath` (+ `SearchStatistics`): cats, givens, numbered path, attempts abandoned at the current level, undo log. Counters are calculated over the full trace.
- `ExclusionMap` (+ `ReasonStyle`): faint crosses calculated from the cats, solid crosses from rejections with the blocking cat found by matching the reason against the cats, the blocker's zone, undo log.
- `StepNarrator`: plain-language step text and cross tooltips.
- `SimulationPlayer`: delegates board state, adds learning mode and `SeekToStep`.

## Risks & Open Questions
- Colored crosses on colored region tiles: a white halo under each cross keeps them readable.
- Faint crosses are calculated per render (at most 144 cells × 12 cats), which is negligible.

## Steps
1. [x] Save this plan
2. [x] Create SearchPath and SearchStatistics
3. [x] Create ExclusionMap and ReasonStyle
4. [x] Create StepNarrator
5. [x] Update SimulationPlayer (regions, givens, delegation, learning mode, SeekToStep)
6. [x] Add unit tests for SearchPath, ExclusionMap, StepNarrator and the player changes (15 tests, Web 55 passing)
7. [x] Update SimulationBoard rendering and styles
8. [x] Update Simulate page controls, path panel, counters and legend
9. [x] Update README, ARCHITECTURE, AGENTS (DEVELOPER and copilot-instructions needed no change)
10. [x] Build and run all tests (232 passing, 0 errors)
