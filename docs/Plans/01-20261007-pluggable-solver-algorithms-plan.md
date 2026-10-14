# 🎯 Pluggable solver algorithms

## Understanding
Refactor solving so multiple MeowBreaker algorithms can coexist. Config sets a default and an allow-list; the UI can pick an algorithm per request. The algorithm used is stored with each puzzle and shown in the UI, and the fingerprint cache is separate per algorithm. Add a simple row-by-row backtracking solver as the second implementation, and organize solvers in per-algorithm folders.

## Assumptions
- Algorithm ids are kebab-case strings: `backtracking-mrv` (existing) and `row-by-row` (new). A `SolverAlgorithm` value object validates them.
- `IMeowBreakerSolver` gains `SolverAlgorithm Algorithm` and `string DisplayName`.
- Fingerprint format bumps to `v2;{algorithm};{N};...`. Existing v1 rows stay readable as history and get `Algorithm = backtracking-mrv` through the migration default; they simply won't be cache hits anymore.
- Config section `Solvers` with `Default` and `Enabled`; validated at API startup (fail fast). The Application layer gets a plain `SolverOptions` POCO (no Options package added).
- An unknown or disabled algorithm in a request → `UnsupportedSolverAlgorithmException : DomainException` → HTTP 400.
- New endpoint `GET api/puzzles/algorithms` returns the default and the enabled list for the UI dropdown.

## Approach
Domain: add `Models/SolverAlgorithm.cs`; extend `IMeowBreakerSolver`; move the existing solver to `Services/Solvers/BacktrackingMrv/` (with its md doc) and add `Services/Solvers/RowByRow/RowByRowBacktrackingSolver.cs`. `Puzzle.Create` takes the algorithm, stores it, and passes it into `BoardFingerprint.Compute`.
Application: `Solvers/SolverOptions`, `Solvers/SolverCatalog` (resolve by id, default, enabled list, startup validation), `GetSolverAlgorithmsHandler`; `SolvePuzzleCommand.Algorithm`; `SolvePuzzleHandler` uses the catalog, and its layout-only cache lookup uses the same algorithm; `PuzzleDto.Algorithm`.
Infrastructure: map an `Algorithm` column plus an EF migration `AddSolverAlgorithm` with default `backtracking-mrv`.
API: bind config, validate at startup, add the endpoint, update appsettings.
Web: mirror the models, client `GetAlgorithmsAsync`, `BoardEditor.ToRequest(algorithm)`, a Home dropdown, and an algorithm label on History/Details.

## Key Files
- SudokuBreaker.Domain/Services/IMeowBreakerSolver.cs, Models/Puzzle.cs, Models/BoardFingerprint.cs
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
- ✅ **Add SolverAlgorithm value object and extend IMeowBreakerSolver**
- ✅ **Move the backtracking MRV solver into Solvers/BacktrackingMrv and add the RowByRow solver**
- ✅ **Update Puzzle and BoardFingerprint for the per-algorithm identity (v2)**
- ✅ **Add SolverOptions, SolverCatalog, the algorithms query and update the solve command/handler/DTO/DI**
- ✅ **Map the Algorithm column and generate the EF migration**
- ✅ **Wire API config, startup validation, the algorithms endpoint and appsettings**
- ✅ **Update Web models, the client, BoardEditor and the UI (Home dropdown, History/Details label)**
- ✅ **Update and add tests across Domain, Application and Web**
- ✅ **Update docs (ARCHITECTURE, DEVELOPER, AGENTS, copilot-instructions, solver md files)**
- ✅ **Build and run the full test suite**

---

## 🔁 Handoff notes (session closed 2026-10-08)

### State
- All work is implemented and **validated** but **uncommitted** on branch `develop`.
- Last validation: `dotnet build` 0 warnings / 0 errors; `dotnet test` **154/154** (Domain 71, Application 41, Web 24, Infrastructure 18).
- Only docs changed after that run (link fixes, README/AGENTS API table entries); no code impact.

### What was delivered
| Layer | Change |
|---|---|
| Domain | `Models/SolverAlgorithm.cs` (ids `backtracking-mrv`, `row-by-row`), `Exceptions/UnsupportedSolverAlgorithmException.cs`, `IMeowBreakerSolver.Algorithm`/`DisplayName`, solvers moved to `Services/Solvers/BacktrackingMrv/` and `Services/Solvers/RowByRow/`, `Puzzle.Algorithm`, `BoardFingerprint` **v2** = `v2;{algorithm};{N};{regions};{marks}` |
| Application | `Solvers/SolverOptions.cs`, `Solvers/SolverCatalog.cs`, `Solvers/GetSolverAlgorithms.cs` (+ `SolverAlgorithmsDto`/`SolverAlgorithmDto` in `PuzzleDtos.cs`), `SolvePuzzleCommand.Algorithm`, `PuzzleDto.Algorithm`, `SolvePuzzleHandler` resolves via catalog and uses the algorithm for exact and layout-only cache lookups, DI registers both solvers + catalog |
| Infrastructure | `Algorithm` TEXT(64) column; migration `20261007174254_AddSolverAlgorithm` backfills `backtracking-mrv` |
| API | `Solvers:Default` / `Solvers:Enabled` in `appsettings.json`, bound in `Program.cs` and validated at startup (fail fast), `GET api/puzzles/algorithms` |
| Web | Models mirrored in `Api/PuzzleApiModels.cs`, `PuzzleApiClient.GetAlgorithmsAsync`, `BoardEditor.Algorithm`, Home dropdown (shown when >1 enabled) + algorithm in result, label on History/Details |
| Tests | `SolverAlgorithmTests`, `MeowBreakerSolverContractTests` (theories over every solver), `SolverCatalogTests`, cross-algorithm cases in `SolvePuzzleHandlerCacheTests`, Web client/editor algorithm tests |
| Docs | README, AGENTS, `.github/copilot-instructions.md`, `docs/ARCHITECTURE.md`, `docs/DEVELOPER.md`, `BACKTRACKING-MRV-SOLVER.md` updated; plans moved to `docs/Plans/` (`NN-yyyyMMdd-<topic>-plan.md`), convention added to copilot-instructions; `SudokuBreaker.slnx` lists both plans under `/docs/Plans/` |

### Decisions made
- Old v1 fingerprints are **not migrated**; old rows stay as history but are no longer cache hits (accepted).
- `SolverOptions` is a plain POCO bound manually; no `Microsoft.Extensions.Options` package added to Application.
- Unknown/disabled algorithm in a request → `UnsupportedSolverAlgorithmException` → HTTP 400 via the existing `DomainExceptionHandler`.
- Row-by-row solver is intentionally simple (exploration baseline); MRV remains the default.

### Pitfalls hit during the session (avoid repeating)
- Visual Studio sometimes showed a **stale buffer** of `.github/copilot-instructions.md` while the on-disk file was already updated; always verify on disk (`Select-String`) rather than trusting the open editor.
- String-replace edits on long Markdown tables truncated rows twice; re-read the file after each edit.
- Moving files broke relative links in `BACKTRACKING-MRV-SOLVER.md` and the kickoff plan; a link-check script was run (31 links, all valid) – rerun it after any future move.

### Next steps for a new session
1. Review `git status` / `git diff`, then **Keep All** in Copilot and commit with the prepared message (`feat: support multiple pluggable solver algorithms` … `BREAKING CHANGE: fingerprint v1 → v2`).
2. Optional follow-ups (not started): solver time budget (`DEVELOPER.md` known issue 7), touch/pointer events for board painting, tuning `MarkClassifier` for white crosses, adding further algorithms under `Services/Solvers/<Algorithm>/` and registering them in `Application/DependencyInjection.cs` + `appsettings.json`.

