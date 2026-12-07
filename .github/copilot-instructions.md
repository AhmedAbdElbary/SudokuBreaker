# Copilot instructions – SudokuBreaker

SudokuBreaker solves **MeowBreaker** puzzles: on an N×N board split into N colored regions, place N cats so there is exactly one per row, column and region, and no two cats touch (diagonals included). Users paint the board in a Blazor UI or upload a screenshot (analyzed with ImageSharp). Results are stored in SQLite and deduplicated by a SHA-256 fingerprint.

For full details, read [AGENTS.md](../AGENTS.md), [docs/DEVELOPER.md](../docs/DEVELOPER.md) and [docs/ARCHITECTURE.md](../docs/ARCHITECTURE.md). This file is the short version.

## Stack

- .NET 10 (`net10.0`), C# 14, nullable enabled, implicit usings. Solution: `SudokuBreaker.slnx`.
- API: ASP.NET Core controllers, ProblemDetails, OpenAPI (Development only), EF Core SQLite 10.0.12 with migrations applied at startup.
- Web: Blazor Web App (**Interactive Server** in `SudokuBreaker.Web`) and standalone **Blazor WebAssembly** (`SudokuBreaker.Wasm` for GitHub Pages), sharing UI components, `IPuzzleClient`, `Board/`, `Simulation/`, Bootstrap 5, and `wwwroot/js/cropper.js` via `SudokuBreaker.Web.Shared` (RCL).
- Imaging: `SudokuBreaker.ImageProcessing` using **SixLabors.ImageSharp 3.1.12 – pinned. Never upgrade to 4.x** (commercial license). Referenced by both `SudokuBreaker.Infrastructure` and `SudokuBreaker.Wasm`.
- Tests: xUnit 2.9.3. Baseline **241 passing** (Domain 101, Application 53, Web/WASM 62, Infrastructure 25). Build baseline **0 errors**; only the known NU1902/NU1903 ImageSharp audit warnings.
- Containers: `SudokuBreaker.API/Dockerfile`, `SudokuBreaker.Web/Dockerfile`, root `docker-compose.yml` (API :5232, Web :5244, SQLite in volume `sudokubreaker-data` at `/app/data`).

## Architecture rules (do not break)

```
Domain  ←  Application  ←  Infrastructure  ←  API          Web ──HTTP──► API
```

- **Domain** has no project or package references. It holds rules, value objects, the `Puzzle` aggregate, the solvers (`IMeowBreakerSolver` implementations under `Services/Solvers/<Algorithm>/`) and the repository interface. Algorithm selection lives in `Application/Solvers/SolverCatalog` (configured by API `Solvers:Default`/`Solvers:Enabled`).
- **Application** references Domain only. It holds plain handler classes (registered in `Application/DependencyInjection.cs`), DTOs and ports (`IUnitOfWork`, `IGridImageRecognizer`). **Do not add MediatR** or similar frameworks.
- **Infrastructure** implements the ports (EF Core SQLite, ImageSharp recognizer).
- **API** is a thin adapter: controllers, exception handlers, CORS, OpenAPI, startup migration.
- **Web must not reference backend projects.** It has its own models in `SudokuBreaker.Web/Api/PuzzleApiModels.cs`. When an API contract changes, update the Application DTOs, the Web models, `PuzzleApiClient` and its tests together.
- The API project file is `SudokuBreaker.Api.csproj` and the assembly is `SudokuBreaker.Api.dll`, even though the folder is `SudokuBreaker.API`.

## Domain invariants

- `Board`: 5 ≤ N ≤ 12, square, region ids ≥ 0, exactly N distinct ids. Contiguity is not enforced.
- `PlacedMarks.EnsureValidFor(board)`: marks inside the board; given cats don't share a row, column or region and don't touch. Conflicts surface as `conflictingCells` in the API ProblemDetails.
- `Puzzle` state: `Created → Solved | Unsolvable`, once.
- `BoardFingerprint` = SHA-256 of `v2;{algorithm};{N};{regions renumbered by first appearance};{sorted marks}`. Marks count only when `RespectPlacedMarks` is true. **Changing the format invalidates stored fingerprints** – bump the `v2` prefix and plan a migration.

## Error handling

- Rule violations → `DomainException` subclasses → HTTP 400 ProblemDetails.
- Unreadable screenshot → `ImageRecognitionException` → HTTP 422.
- An unsolvable puzzle is a **normal result** (`Status = "Unsolvable"`, HTTP 422 with a `PuzzleDto`), not an exception.
- Upload limits must stay intact: 10 MB, MIME allow-list, 40 MP decode limit, crop validation (all four crop values or none, in source-image pixels).

## Coding conventions

- **Block namespaces** (`namespace X { ... }`), not file-scoped.
- Match each file's indentation: some files use tabs (API `Program.cs`, Infrastructure DI, several Razor pages), most use 4 spaces.
- `sealed` records for DTOs and immutable types; `readonly record struct` for small value objects.
- Short XML `/// <summary>` on public types and members. Avoid other comments unless the code is non-obvious.
- Guard clauses with `ArgumentNullException.ThrowIfNull`; domain exception messages include `(row,column)` coordinates.
- Async methods end in `Async` and take `CancellationToken cancellationToken = default` as the last parameter. Pass tokens through; no sync-over-async.
- Use `TimeProvider` for time, never `DateTime.UtcNow` directly.
- Don't add NuGet packages unless necessary.

## Blazor UI conventions

- Keep editor logic in `SudokuBreaker.Web/Board/BoardEditor.cs` (unit-testable); keep Razor components thin.
- Scoped CSS per component (`*.razor.css`); use `::deep` for elements created by JS.
- JS interop modules must be disposed and must handle `JSDisconnectedException`.
- Page titles follow `<PageTitle>{Page} · SudokuBreaker</PageTitle>`; each page has one `<h1>` (used by `FocusOnNavigate`).
- Board painting currently uses mouse events (no touch support). Prefer pointer events for new interaction code.

## Tests

- Domain/Application test names: `Method_Scenario_Expectation`. Infrastructure/Web: `Sentence_style_names`.
- Reuse fixtures: `TestBoards.Level337` (canonical solvable 9×9) and `TestBoards.Unsolvable5x5`, `tests/SudokuBreaker.Application.Tests/Fakes/Fakes.cs`, and `ScreenshotBuilder` for recognition tests.
- Tests must stay self-contained: no running API, database file or network.
- Add tests for new behavior in the matching test project.

## Implementation Plans

- Always save implementation plans in `docs/Plans/` using the name format `NN-yyyyMMdd-<topic>-plan.md`, and keep them updated as steps complete.

## Commands (PowerShell, from repo root, one at a time)

```powershell
dotnet build SudokuBreaker.slnx --nologo -v q
dotnet test  SudokuBreaker.slnx --nologo -v q
dotnet run --project SudokuBreaker.API --launch-profile http   # http://localhost:5232
dotnet run --project SudokuBreaker.Web --launch-profile http   # http://localhost:5244
docker compose up --build -d                                   # full stack in containers
dotnet ef migrations add <Name> --project SudokuBreaker.Infrastructure --startup-project SudokuBreaker.API --output-dir Persistence/Migrations
```

If a build fails with `MSB3027`/`MSB3021` (file locked), the apps are still running – stop them first.

## Docker

- Both Dockerfiles use the **repository root** as build context.
- If you add a project reference to the API, add its `.csproj` `COPY` line before `dotnet restore` in `SudokuBreaker.API/Dockerfile`.
- The Web image must stay free of backend projects.

## Known pitfalls

- Screenshot recognition is validated only on synthetic images. `MarkClassifier` detects **dark** crosses, while the real game draws **white** crosses. Treat recognition changes as tuning work and cover them with `ScreenshotBuilder` tests.
- No authentication, authorization or rate limiting. Don't present the app as production-ready.
- `UseHttpsRedirection` logs "Failed to determine the https port" on `http` profiles and in containers. This is harmless.
- Never run `git clean` or `git checkout -- .`; preserve the local `sudokubreaker.db` and `*.user` files.
- After editing files, verify the change was saved on disk.

## Definition of done

1. Build: 0 warnings, 0 errors.
2. All tests pass; the count is ≥ 236 unless tests were removed on purpose.
3. Layer rules hold; Domain still has no packages.
4. Contract changes are mirrored in the Web models and client tests.
5. User- or developer-visible changes are reflected in `README.md`, `docs/DEVELOPER.md`, `docs/ARCHITECTURE.md` and/or `AGENTS.md`.
