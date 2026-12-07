# AGENTS.md – Instructions for AI coding agents

This file gives AI agents (Copilot, Codex, Claude, Cursor, etc.) everything they need to **work on, test, assess or inspect** this repository safely. Read it fully before making changes.

- Public overview: [README.md](README.md)
- Setup, ops and known issues: [docs/DEVELOPER.md](docs/DEVELOPER.md)
- Detailed code and test reference: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- Implementation plan and phase history: [docs/Plans/](docs/Plans/)
- Condensed GitHub Copilot instructions: [.github/copilot-instructions.md](.github/copilot-instructions.md) (keep in sync with this file)

---

## 1. What this project is

**SudokuBreaker** solves **MeowBreaker** puzzles: on an N×N board split into N colored regions, place N cats so there is exactly one per row, column and region, and no two cats touch (diagonals included). Users paint the board in a Blazor UI or upload a screenshot that is analyzed with ImageSharp. They can optionally keep the cats and crosses already placed. Results are stored in SQLite and deduplicated by a SHA-256 fingerprint.

## 2. Ground truth facts

| Fact | Value |
|---|---|
| Repo root | `SudokuBreaker/` · solution `SudokuBreaker.slnx` |
| Default branch for work | `develop` (remote `origin` = https://github.com/AhmedAbdElbary/SudokuBreaker) |
| Target framework | `net10.0` everywhere (C# 14, nullable enabled, implicit usings) |
| Projects | `SudokuBreaker.Domain`, `.Application`, `.ImageProcessing`, `.Infrastructure`, `.API` (**file is `SudokuBreaker.Api.csproj`, assembly `SudokuBreaker.Api.dll`**), `.Web.Shared` (RCL), `.Web` (Blazor Server), `.Wasm` (Blazor WebAssembly for GitHub Pages), plus 4 test projects under `tests/` |
| Packages | EF Core SQLite 10.0.12, EF Design 10.0.12, AspNetCore.OpenApi 10.0.12, **SixLabors.ImageSharp 3.1.12 (pinned)**, xUnit 2.9.3, Test SDK 17.14.1, xunit.runner.visualstudio 3.1.4, coverlet 6.0.4 |
| API URL (dev) | http://localhost:5232 (https 7000) |
| Web URL (dev) | http://localhost:5244 (https 7001) |
| Web → API config | `SudokuBreaker.Web/appsettings.json` → `Api:BaseUrl` = `http://localhost:5232/` |
| DB | SQLite `Data Source=sudokubreaker.db` (relative to the API working directory). Migrations run automatically at API startup |
| Test baseline | **241 passing** (Domain 101, Application 53, Web/WASM 62, Infrastructure 25) |
| Build baseline | **0 errors**; only the known NU1902/NU1903 ImageSharp audit warnings (ImageSharp stays pinned) |

## 3. Architecture rules (do not break)

```
Domain  ←  Application  ←  Infrastructure  ←  API          Web ──HTTP──► API
```

1. **Domain** references nothing (no NuGet packages). It holds rules, value objects, the aggregate, the solver and the repository interface.
2. **Application** references Domain only (plus DI abstractions). It holds use-case handlers, DTOs and ports (`IUnitOfWork`, `IGridImageRecognizer`).
3. **Infrastructure** implements the ports: EF Core SQLite and the ImageSharp recognizer.
4. **API** is a thin HTTP adapter: controllers, ProblemDetails handlers, CORS, OpenAPI, startup migration.
5. **Web** must **not** reference backend projects. It has its own models in `SudokuBreaker.Web/Api/PuzzleApiModels.cs`. **If you change an API contract, update both** `Application/.../*Dtos.cs` and the Web models, plus `PuzzleApiClient` and its tests.
6. Handlers are plain classes registered in `Application/DependencyInjection.cs`. **Do not add MediatR** or other frameworks unless asked.
7. Use `TimeProvider` for time and `CancellationToken` everywhere it is async.
8. Errors: rule violations → `DomainException` subclasses (HTTP 400). Unreadable screenshot → `ImageRecognitionException` (422). An unsolvable puzzle is a **normal result** (`Status = "Unsolvable"`, HTTP 422), not an exception.

## 4. Key domain invariants

- `Board`: 5 ≤ N ≤ 12, square, ids ≥ 0, **exactly N distinct region ids**. Contiguity is not enforced.
- `PlacedMarks.EnsureValidFor(board)`: marks are inside the board, and the given cats don't share a row, column or region and don't touch. On failure, the `ConflictingCells` list goes to the API's `conflictingCells`.
- `Solution.Create`: exactly N cats, one per row, column and region, none adjacent (8-neighborhood).
- `Puzzle`: `Created → Solved | Unsolvable` only, once.
- `BoardFingerprint`: SHA-256 of `v2;{algorithm};{N};{regions renumbered by first appearance};{sorted marks}`. Marks are only included when `RespectPlacedMarks` is true; each solver algorithm has its own cache entries. **Changing the canonical format invalidates all stored fingerprints.** Bump the `v2` prefix and plan a migration if you must change it.
- The solver tracks row, column and region occupancy with `bool[]` arrays; there is no solver-side size cap beyond `Board.MaxSize`.
- Solver traces (`Domain/Models/Tracing/`): `ITraceableMeowBreakerSolver` emits `Given`, `Candidate`, `Rejected` (with `RejectionReason`), `Placed`, `Backtracked` and `DeadEnd` steps. At most **100,000** steps are kept (`CappedSolverStepRecorder`); `TotalSteps` still counts all. Deterministic solvers (`IsDeterministic = true`, all current ones) are **not persisted** – their traces are regenerated on demand. Non-deterministic solvers record during the real solve and are saved asynchronously to `PuzzleTraces` through `ITraceWriteQueue` (bounded channel, drops when full; a missing trace is regenerated with `isRegenerated = true`).

## 5. Where things live

| Task | File(s) |
|---|---|
| Game rules / validation | `SudokuBreaker.Domain/Models/*.cs` |
| Solver algorithms | `SudokuBreaker.Domain/Services/Solvers/<Algorithm>/` (`BacktrackingMrv`, `RowByRow`), contract `IMeowBreakerSolver`, ids in `Models/SolverAlgorithm.cs` |
| Algorithm selection / config | `SudokuBreaker.Application/Solvers/` (`SolverCatalog`, `SolverOptions`), API `appsettings.json` → `Solvers` |
| Solve use case + caching | `SudokuBreaker.Application/Puzzles/Commands/SolvePuzzleHandler.cs` |
| DTOs / mapping | `SudokuBreaker.Application/Puzzles/Dtos/PuzzleDtos.cs`, `PuzzleMapper.cs` |
| Screenshot contracts | `SudokuBreaker.Application/Screenshots/*.cs` |
| Recognition pipeline | `SudokuBreaker.Infrastructure/ImageProcessing/*.cs` (`ImageSharpGridRecognizer`, `BoardLocator`, `GridDetector`, `RegionClusterer`, `MarkClassifier`, `Picture`, `LabColor`) |
| Persistence | `SudokuBreaker.Infrastructure/Persistence/*` (DbContext, configuration, JSON helpers, repository, migrations) |
| HTTP endpoints | `SudokuBreaker.API/Controllers/PuzzlesController.cs`, `ScreenshotsController.cs` |
| Error mapping | `SudokuBreaker.API/ErrorHandling/*.cs` |
| UI page | `SudokuBreaker.Web/Components/Pages/Home.razor` (+ `History.razor`, `PuzzleDetails.razor`, `Simulate.razor`) |
| Solver simulation | `SudokuBreaker.Web/Components/Board/SimulationBoard.razor`, playback logic `Web/Simulation/SimulationPlayer.cs` (testable), explanation logic `Web/Simulation/SearchPath.cs`, `ExclusionMap.cs`, `SearchStatistics.cs`, `StepNarrator.cs` (testable) |
| Board rendering / style | `SudokuBreaker.Web/Components/Board/BoardGrid.razor` (+ `.razor.css`) |
| Editor logic (testable) | `SudokuBreaker.Web/Board/BoardEditor.cs`, `RegionPalette.cs` |
| Crop UI | `SudokuBreaker.Web/Components/Board/ImageCropper.razor`, `wwwroot/js/cropper.js` |
| API client | `SudokuBreaker.Web/Api/PuzzleApiClient.cs`, `PuzzleApiModels.cs` |
| Test fixtures | `tests/*/TestBoards.cs`, `tests/SudokuBreaker.Application.Tests/Fakes/Fakes.cs`, `tests/SudokuBreaker.Infrastructure.Tests/ImageProcessing/ScreenshotBuilder.cs` |

## 6. Commands

Run from the repo root in PowerShell. Run commands **one at a time**.

```powershell
dotnet build SudokuBreaker.slnx --nologo -v q
dotnet test  SudokuBreaker.slnx --nologo -v q
dotnet test  tests/SudokuBreaker.Web.Tests --nologo -v q          # single project
dotnet test  SudokuBreaker.slnx --filter "FullyQualifiedName~Fingerprint"

# Run (two background processes)
dotnet run --project SudokuBreaker.API --launch-profile http       # :5232
dotnet run --project SudokuBreaker.Web --launch-profile http       # :5244

# API smoke checks
curl.exe http://localhost:5232/api/puzzles/history
curl.exe -F "image=@C:\path\shot.png;type=image/png" http://localhost:5232/api/puzzles/analyze
curl.exe -F "image=@C:\path\shot.png;type=image/png" -F cropX=40 -F cropY=200 -F cropWidth=300 -F cropHeight=300 http://localhost:5232/api/puzzles/analyze

# Full stack in containers (API + Web + SQLite volume)
docker compose up --build -d                                       # Web :5244, API :5232
docker compose down

# EF migration
dotnet ef migrations add <Name> --project SudokuBreaker.Infrastructure --startup-project SudokuBreaker.API --output-dir Persistence/Migrations
```

**Locked files:** if a build fails with `MSB3027`/`MSB3021` "file is locked by SudokuBreaker.Api/Web", the apps are still running. Stop them, or to only check compilation, build to a temporary folder: `dotnet build SudokuBreaker.Web -o "$env:TEMP\sbweb-check"`.

**Rendered UI check without a browser:** `Invoke-WebRequest http://localhost:5244/ -UseBasicParsing` and grep the HTML. Static assets: `/js/cropper.js`, `/SudokuBreaker.Web.styles.css`.

**Generating a test screenshot in PowerShell:** use `System.Drawing` (Windows) to draw a 5×5 board of colored squares on a light background and save it as PNG, then post it to `/analyze`. In tests, prefer `ScreenshotBuilder`.

## 7. Definition of done for any change

1. `dotnet build SudokuBreaker.slnx` → **0 warnings, 0 errors** (warnings count as regressions).
2. `dotnet test SudokuBreaker.slnx` → all tests pass. The count must be ≥ 236 unless tests were removed on purpose.
3. New behavior has tests in the matching test project (see the conventions below).
4. Layer rules (§3) still hold. Domain still has no packages.
5. Contract changes are mirrored in the Web models and client tests.
6. If behavior visible to users or developers changed, update `README.md`, `docs/DEVELOPER.md` and/or `docs/ARCHITECTURE.md`.

## 8. Coding conventions

- Block namespaces (`namespace X { ... }`), **not** file-scoped. Match the existing indentation of each file: some use tabs (API `Program.cs`, Infrastructure DI), most use 4 spaces.
- Use `sealed` records for DTOs and immutable value types. Prefer `readonly record struct` for small value objects.
- XML `/// <summary>` on public types and members, in the existing short style. Avoid other comments unless the code is non-obvious.
- Guard clauses: `ArgumentNullException.ThrowIfNull`, domain exceptions with clear messages that include the coordinates `(row,column)`.
- Async methods end in `Async` and take `CancellationToken cancellationToken = default` as the last parameter.
- Tests: xUnit. Domain/Application test names use `Method_Scenario_Expectation`; Infrastructure/Web use `Sentence_style_names`. Use the existing fakes and builders.
- UI: keep logic in `BoardEditor` (testable) and keep Razor thin. Scoped CSS per component. Use `::deep` for elements created by JS.
- Don't add packages unless necessary. **Never upgrade ImageSharp to 4.x** (license).

## 9. Known issues and pitfalls (read before "fixing" things)

- Docker: both Dockerfiles use the **repo root as build context** (`docker compose up --build`). If you add a project reference to the API, add its `.csproj` `COPY` line before `dotnet restore` in `SudokuBreaker.API/Dockerfile`. The Web image must stay free of backend projects.
- Many recent files are uncommitted (`git status`). Don't run `git clean` or `git checkout -- .`.
- Recognition is validated only on synthetic screenshots. `MarkClassifier` detects **dark** crosses, but the real game draws **white** crosses on colored tiles. Treat recognition changes as tuning work and add tests with `ScreenshotBuilder`.
- Board painting uses mouse events, so touch is unsupported.
- No auth or rate limiting. Don't expose this as-is (see DEVELOPER.md §9).
- `UseHttpsRedirection` logs "Failed to determine the https port" on `http` profiles. This is harmless.
- File-editing tools in some IDE agents have occasionally failed to save. **After editing, verify on disk** (e.g. `Select-String -Path <file> -Pattern '<new text>' -Quiet`).

## 10. Assessment / inspection checklist

When asked to review or audit:
- [ ] Layer references (`*.csproj` `ProjectReference`) follow §3.
- [ ] Every new rule is enforced in the Domain constructors and factories, and tested.
- [ ] Fingerprint format is unchanged, or versioned.
- [ ] Controllers stay thin. Status codes match the ARCHITECTURE.md §6 tables.
- [ ] `ProblemDetails` is used for all errors. `conflictingCells` is preserved.
- [ ] Upload limits (10 MB, MIME allow-list, 40 MP decode limit, crop validation) are intact.
- [ ] No sync-over-async, `CancellationToken` passed through, `TimeProvider` used.
- [ ] JS interop disposes its references and handles `JSDisconnectedException`.
- [ ] Build has 0 warnings and all tests are green.

## 11. API contract quick reference

```jsonc
// POST /api/puzzles/solve
{ "regions": [[0,0,1,...], ...], "marks": [{ "row": 0, "column": 1, "mark": "Cat" | "Crossed" }], "respectPlacedMarks": true, "algorithm": "backtracking-mrv" | null }
// 200 | 422 →
{ "id": "guid", "fingerprint": "64-hex", "status": "Solved" | "Unsolvable", "size": 9, "algorithm": "backtracking-mrv",
  "regions": [[...]], "marks": [...], "cats": [{ "row": 0, "column": 3 }],
  "createdAt": "...", "solvedAt": "...", "solveDurationMs": 1.2, "fromCache": false }
// 400 → ProblemDetails { title, detail, status, type, conflictingCells?: [{row,column}] }

// POST /api/puzzles/analyze  (multipart: image, [cropX, cropY, cropWidth, cropHeight])
// 200 →
{ "imageWidth": 700, "imageHeight": 700, "gridBounds": { "x": 40, "y": 200, "width": 301, "height": 301 },
  "size": 5, "regions": [[...]], "marks": [{ "row": 1, "column": 2, "mark": "Cat" }],
  "isValidBoard": true, "warnings": [], "regionColors": ["#9b7ad8", ...] }
// 400 bad crop/no image · 413 >10 MB · 415 bad MIME · 422 not recognized

// GET /api/puzzles/algorithms    → 200 { "default": "backtracking-mrv", "algorithms": [{ "id", "displayName" }] }
// GET /api/puzzles/{id}          → 200 PuzzleDto | 404
// GET /api/puzzles/{id}/trace    → 200 { puzzleId, size, totalSteps, isTruncated, isRegenerated, steps: [{ kind, row, column, reason? }] } | 404
// GET /api/puzzles/history?count → 200 PuzzleDto[] (count clamped 1–100, default 20)
```

## 12. Reference puzzle for tests

`TestBoards.Level337` (9×9) in `tests/SudokuBreaker.Domain.Tests/TestBoards.cs` and `tests/SudokuBreaker.Application.Tests/TestBoards.cs` is the canonical solvable board. `TestBoards.Unsolvable5x5` is the canonical unsolvable board. Reuse them.
