# 🎯 Pluggable solver algorithms

## Understanding
Refactor solving so multiple MeowDoku algorithms can coexist. Config sets a default and an allow-list; the UI can pick an algorithm per request. The algorithm used is stored with each puzzle and shown in the UI, and the fingerprint cache is separate per algorithm. Add a simple row-by-row backtracking solver as the second implementation, and organize solvers in per-algorithm folders.

## Assumptions
- Algorithm ids are kebab-case strings: `backtracking-mrv` (existing) and `row-by-row` (new). A `SolverAlgorithm` value object validates them.
- `IMeowDokuSolver` gains `SolverAlgorithm Algorithm` and `string DisplayName`.
- Fingerprint format bumps to `v2;{algorithm};{N};...`. Existing v1 rows stay readable as history and get `Algorithm = backtracking-mrv` through the migration default; they simply won't be cache hits anymore.
- Config section `Solvers` with `Default` and `Enabled`; validated at API startup (fail fast). The Application layer gets a plain `SolverOptions` POCO (no Options package added).
- An unknown or disabled algorithm in a request → `UnsupportedSolverAlgorithmException : DomainException` → HTTP 400.
- New endpoint `GET api/puzzles/algorithms` returns the default and the enabled list for the UI dropdown.

## Approach
Domain: add `Models/SolverAlgorithm.cs`; extend `IMeowDokuSolver`; move the existing solver to `Services/Solvers/BacktrackingMrv/` (with its md doc) and add `Services/Solvers/RowByRow/RowByRowBacktrackingSolver.cs`. `Puzzle.Create` takes the algorithm, stores it, and passes it into `BoardFingerprint.Compute`.
Application: `Solvers/SolverOptions`, `Solvers/SolverCatalog` (resolve by id, default, enabled list, startup validation), `GetSolverAlgorithmsHandler`; `SolvePuzzleCommand.Algorithm`; `SolvePuzzleHandler` uses the catalog, and its layout-only cache lookup uses the same algorithm; `PuzzleDto.Algorithm`.
Infrastructure: map an `Algorithm` column plus an EF migration `AddSolverAlgorithm` with default `backtracking-mrv`.
API: bind config, validate at startup, add the endpoint, update appsettings.
Web: mirror the models, client `GetAlgorithmsAsync`, `BoardEditor.ToRequest(algorithm)`, a Home dropdown, and an algorithm label on History/Details.

## Key Files
- SudokuBreaker.Domain/Services/IMeowDokuSolver.cs, Models/Puzzle.cs, Models/BoardFingerprint.cs
- SudokuBreaker.Application/Puzzles/Commands/SolvePuzzleHandler.cs, DependencyInjection.cs
- SudokuBreaker.Infrastructure/Persistence/Configurations/PuzzleConfiguration.cs
- SudokuBreaker.API/Program.cs, Controllers/PuzzlesController.cs, appsettings.json
- SudokuBreaker.Web/Api/*, Board/BoardEditor.cs, Components/Pages/Home.razor

## Risks & Open Questions
- The fingerprint format change invalidates cache hits for old rows (accepted per user choice).
- The row-by-row solver is slower on hard boards; it is fine for N ≤ 12 and is intended for exploration.

**Progress**: 100% [██████████]

**Last Updated**: 2026-10-08 06:05:08

## 📝 Plan Steps
- ✅ **Add SolverAlgorithm value object and extend IMeowDokuSolver**
- ✅ **Move the backtracking MRV solver into Solvers/BacktrackingMrv and add the RowByRow solver**
- ✅ **Update Puzzle and BoardFingerprint for the per-algorithm identity (v2)**
- ✅ **Add SolverOptions, SolverCatalog, the algorithms query and update the solve command/handler/DTO/DI**
- ✅ **Map the Algorithm column and generate the EF migration**
- ✅ **Wire API config, startup validation, the algorithms endpoint and appsettings**
- ✅ **Update Web models, the client, BoardEditor and the UI (Home dropdown, History/Details label)**
- ✅ **Update and add tests across Domain, Application and Web**
- ✅ **Update docs (ARCHITECTURE, DEVELOPER, AGENTS, copilot-instructions, solver md files)**
- ✅ **Build and run the full test suite**

