# SudokuBreaker – Architecture & Code Reference

> **Audience:** developers who need to understand, change or review the code.
> **Related:** [DEVELOPER.md](DEVELOPER.md) (setup/ops) · [README.md](../README.md) (public) · [Plans/](Plans/) (plans) · [AGENTS.md](../AGENTS.md) (AI agents)

---

## 1. Solution structure

```
SudokuBreaker.slnx
├─ SudokuBreaker.Domain           (net10.0 class library, no packages)
├─ SudokuBreaker.Application      (→ Domain; Microsoft.Extensions.DependencyInjection.Abstractions)
├─ SudokuBreaker.Infrastructure   (→ Application; EF Core SQLite 10.0.12, ImageSharp 3.1.12)
├─ SudokuBreaker.API              (→ Application, Infrastructure; ASP.NET Core Web; file SudokuBreaker.Api.csproj)
├─ SudokuBreaker.Web              (Blazor Web App; no project references; talks HTTP to API)
└─ Tests/
   ├─ SudokuBreaker.Domain.Tests          (→ Domain)
   ├─ SudokuBreaker.Application.Tests     (→ Application)
   ├─ SudokuBreaker.Infrastructure.Tests  (→ Infrastructure)
   └─ SudokuBreaker.Web.Tests             (→ Web)
```

### Dependency graph

```
		┌──────────────┐
		│   Domain     │  ← pure C#, rules + solver
		└──────▲───────┘
			   │
		┌──────┴───────┐
		│ Application  │  ← use cases, DTOs, ports (IUnitOfWork, IGridImageRecognizer)
		└──────▲───────┘
			   │
		┌──────┴───────┐
		│Infrastructure│  ← adapters: EF Core SQLite, ImageSharp
		└──────▲───────┘
			   │
		┌──────┴───────┐      HTTP/JSON       ┌──────────────┐
		│     API      │ ◄─────────────────── │     Web      │  (Blazor Server)
		└──────────────┘                      └──────────────┘
```

The arrows point toward stable abstractions (the Dependency Inversion Principle). The Domain does not know about persistence, HTTP or images.

---

## 2. Patterns used

| Pattern | Where | Why |
|---|---|---|
| **Domain-Driven Design – Aggregate Root** | `Puzzle` | It is the only consistency boundary. Status changes (`MarkSolved`/`MarkUnsolvable`) enforce the invariants. |
| **Value Objects** | `Board`, `CellPosition`, `RegionId`, `PlacedMarks`, `Solution`, `BoardFingerprint`, `SolverAlgorithm` | Immutable and validated when constructed. Equality is by value (record structs where it makes sense). |
| **Domain Service** | `IMeowBreakerSolver` / `BacktrackingMeowBreakerSolver`, `RowByRowBacktrackingSolver` | Solving is a stateless operation over value objects. It does not belong on the aggregate. |
| **Strategy + registry** | `IMeowBreakerSolver` implementations selected by `SolverCatalog` | Algorithms are interchangeable; configuration picks the default and the enabled set, each request may choose one. |
| **Repository** | `IPuzzleRepository` (Domain) → `PuzzleRepository` (Infrastructure) | Lets the domain store and load aggregates without depending on the ORM. |
| **Unit of Work** | `IUnitOfWork` (Application) → `SudokuBreakerDbContext` | Commits explicitly and turns DB constraint errors into `DuplicatePuzzleException`. |
| **Ports & Adapters (Hexagonal)** | `IGridImageRecognizer` → `ImageSharpGridRecognizer` | Recognition is swappable and testable with fakes. |
| **CQRS-lite (command/query handlers)** | `SolvePuzzleHandler`, `GetPuzzleByIdHandler`, `GetPuzzleHistoryHandler`, `AnalyzeScreenshotHandler`, `GetSolverAlgorithmsHandler` | One class per use case, plain DI, no mediator library. |
| **DTO + Mapper** | `PuzzleDtos`, `PuzzleMapper` | Keeps the domain types out of the HTTP contract. |
| **Factory methods** | `Puzzle.Create`, `Solution.Create`, `Solution.Restore`, `BoardFingerprint.Compute/FromString` | Controlled creation with validation. `Restore` skips re-validation for trusted stored data. |
| **Content-addressed cache / idempotency** | `BoardFingerprint` + unique index | The same input returns the stored result, and races are resolved by the DB constraint. |
| **Exception → ProblemDetails mapping** | `DomainExceptionHandler`, `ImageRecognitionExceptionHandler` | One consistent error format (RFC 9457). |
| **Typed HttpClient** | `PuzzleApiClient` | Encapsulates the API contract for the UI and returns result objects (`SolveOutcome`, `AnalyzeOutcome`) instead of throwing on expected failures. |
| **Presentation model** | `BoardEditor` | The UI state and editing rules are plain C# and unit-testable without rendering. |
| **JS module interop** | `ImageCropper.razor` + `cropper.js` | Isolated, lazily loaded module with explicit `dispose`. |
| **Backtracking + MRV heuristic** | Solver | An exact constraint search that tries the most constrained region first. |
| **Agglomerative clustering in CIE Lab** | `RegionClusterer` | Groups cell colors into exactly N regions in a perceptual color space. |

---

## 3. Domain layer (`SudokuBreaker.Domain`)

### 3.1 Models

#### `CellPosition` (readonly record struct)
- `Row`, `Column` (≥ 0, otherwise `DomainException`).
- `IsAdjacentTo(other)`: true for the 8 neighbors (the "cats cannot touch" rule).
- `ToString()` → `"(row,column)"`.

#### `RegionId` (readonly record struct)
- `Value` ≥ 0. Wraps the raw color id so it can't be confused with other ints.

#### `CellMark` (enum)
`None = 0`, `Cat = 1`, `Crossed = 2`.

#### `Board` (value object)
- `MinSize = 5`, `MaxSize = 12`.
- Built from `IReadOnlyList<IReadOnlyList<int>>`. It validates that the input is non-null, the size is in range, every row has N cells, there are no negative ids and there are **exactly N distinct regions**. All failures throw `InvalidBoardException`.
- Note: regions are **not** checked for contiguity. The game uses contiguous regions, but the rules don't require it.
- `Size`, `Regions` (ordered by first appearance), `RegionAt(row, col | CellPosition)`, `Contains`, `Cells()` (row-major), `ToArray()`.

#### `PlacedMarks` (value object)
- Built from position→mark pairs. It skips `None`, rejects unknown enum values and rejects one cell having two different marks (`InvalidPlacedMarksException`).
- `None` (empty singleton), `IsEmpty`, `Marks`, `Cats`, `Crossed`, indexer (missing → `None`).
- `EnsureValidFor(Board)` checks that all marks are inside the board and that **the given cats don't break the rules**: same row, column or region, or touching. The exception includes `ConflictingCells`, which the API sends back to the UI for highlighting.

#### `Solution` (value object)
- `Create(board, cats)` validates a complete solution: exactly N cats, inside the board, one per row, column and region, none touching. Failures throw `InvalidSolutionException`.
- `Restore(cats)` (internal) rebuilds from storage without re-checking.
- `Cats` are sorted by row then column. `HasCatAt`, `MarkAt` (Cat or Crossed), `IsConsistentWith(PlacedMarks)` (every given cat is in the solution and no crossed cell holds a cat).

#### `BoardFingerprint` (readonly record struct)
- `Length = 64` (lower-case SHA-256 hex).
- `Compute(board, algorithm)` and `Compute(board, marks, algorithm)` build a **canonical** string, `v2;{algorithm};{size};{regions renumbered by first appearance};{sorted marks as row,col,C|X}`, then hash it with SHA-256. Each algorithm therefore has its own cache entries.
- Renumbering means two boards that differ only in their color ids get the same fingerprint. Empty marks produce the same fingerprint as layout-only. Mark order does not matter.
- `FromString` validates the 64-character hex form (used by EF value conversion).

#### `PuzzleStatus` (enum)
`Created = 0`, `Solved = 1`, `Unsolvable = 2`.

#### `Puzzle` (aggregate root)
- `Id` (Guid), `Board`, `Marks`, `Algorithm`, `Fingerprint`, `Status`, `Solution?`, `CreatedAt`, `SolvedAt?`, `SolveDuration?`.
- `Create(board, marks, algorithm, createdAt)` checks the marks against the board, computes the fingerprint and sets the status to `Created`.
- `MarkSolved(solution, duration, solvedAt)` only works from `Created`. It re-validates the solution against the board and checks that it is consistent with the marks.
- `MarkUnsolvable(duration, solvedAt)` only works from `Created`.
- Allowed transitions: `Created → Solved` and `Created → Unsolvable`. Anything else throws `DomainException`.

### 3.2 Exceptions

```
DomainException                      → HTTP 400
 ├─ InvalidBoardException
 ├─ InvalidPlacedMarksException (ConflictingCells)
 ├─ InvalidSolutionException
 └─ UnsupportedSolverAlgorithmException
```

### 3.3 Repository contract
`IPuzzleRepository`: `GetByIdAsync`, `GetByFingerprintAsync`, `GetRecentAsync(count)` (newest first), `AddAsync`. There is no update or delete: puzzles are written once.

### 3.4 Solvers

Every algorithm implements `IMeowBreakerSolver` (`Algorithm`, `DisplayName`, `Solve(board, marks, cancellationToken)`) and lives in `SudokuBreaker.Domain/Services/Solvers/<Algorithm>/`. `SolverAlgorithm` is the stable id (lower-case letters, digits, dashes; max 64) stored with each puzzle and included in its fingerprint.

| Id | Class | Strategy |
|---|---|---|
| `backtracking-mrv` | `BacktrackingMrv/BacktrackingMeowBreakerSolver` | Region with the fewest candidates first (below). |
| `row-by-row` | `RowByRow/RowByRowBacktrackingSolver` | Naive baseline: one cat per row top to bottom, columns left to right. |

To add an algorithm: add a `SolverAlgorithm` constant, implement `IMeowBreakerSolver` in a new folder, register it in `Application/DependencyInjection.cs`, add it to `MeowBreakerSolverContractTests.Solvers` and to `Solvers:Enabled`.

#### `backtracking-mrv`

Full workflow diagrams (Mermaid): [SudokuBreaker.Domain/Services/Solvers/BacktrackingMrv/BACKTRACKING-MRV-SOLVER.md](../SudokuBreaker.Domain/Services/Solvers/BacktrackingMrv/BACKTRACKING-MRV-SOLVER.md).

```
Solve(board, marks):
  marks.EnsureValidFor(board)             // throws on conflicting givens
  state = SearchState(board, marks)       // index regions, mark crossed cells
  place every given cat (fail → null if not placeable)
  return state.Search() ? Solution.Create(board, state.Cats) : null
```

`SearchState` keeps:
- `_rowHasCat`, `_columnHasCat`, `_regionHasCat`: `bool[]` **occupancy arrays**, so the occupancy check costs O(1).
- `_touchingCats[r,c]`: a counter of nearby cats, increased or decreased in a 3×3 window by `UpdateNeighbours`. A cell can take a cat only while its counter is 0.
- `_crossed[r,c]`: cells the user crossed out.
- `_regionCells[i]`: the cells belonging to each region.

`Search()`:
1. If N cats are placed → success.
2. Check for cancellation.
3. **MRV:** for each unfilled region, collect the placeable cells. If any region has 0 candidates → dead end. Pick the region with the **fewest** candidates.
4. For each candidate: `Place` → recurse → `Remove` (backtrack).

The worst case is exponential, but MRV plus the touch counter prunes so much that real 12×12 levels solve in milliseconds. Cancellation goes through the request's `CancellationToken`.

### 3.5 Solver traces (`Models/Tracing/`)
- `SolverStep(Kind, Cell, Reason)` with `SolverStepKind` = `Given`, `Candidate`, `Rejected`, `Placed`, `Backtracked`, `DeadEnd` and `RejectionReason` = `None`, `Crossed`, `Row`, `Column`, `Region`, `Touching` (only `Rejected` carries a reason).
- `ISolverStepRecorder` receives steps; `CappedSolverStepRecorder` keeps at most `100_000` steps while `TotalSteps` counts all of them (`IsTruncated`).
- `SolverTrace` aggregate: `PuzzleId`, `BoardSize`, `Steps`, `TotalSteps`; validates coordinates against the board size.
- `ITraceableMeowBreakerSolver.Solve(board, marks, recorder, ct)` is implemented by both current solvers. `IMeowBreakerSolver.IsDeterministic` decides whether traces are stored (false) or regenerated on demand (true).
- `ISolverTraceRepository`: `GetByPuzzleIdAsync`, `AddAsync`.

---

## 4. Application layer (`SudokuBreaker.Application`)

### 4.1 DI – `DependencyInjection.AddApplication()`
- `TimeProvider.System` (TryAdd, so tests can replace it)
- `IMeowBreakerSolver` → `BacktrackingMeowBreakerSolver` and `RowByRowBacktrackingSolver` (**singletons**, stateless)
- `SolverOptions` (bound from the API `Solvers` section) and `SolverCatalog` (singleton). The catalog validates the configuration, exposes `Default`/`Enabled` and `Resolve(algorithm?)`; a disabled or unknown id throws `UnsupportedSolverAlgorithmException` (HTTP 400).
- Scoped handlers: `SolvePuzzleHandler`, `GetPuzzleByIdHandler`, `GetPuzzleHistoryHandler`, `AnalyzeScreenshotHandler`, `GetSolverAlgorithmsHandler` (`GET api/puzzles/algorithms`)

### 4.2 DTOs (`Puzzles/Dtos/PuzzleDtos.cs`)
- `CellMarkDto` (None/Cat/Crossed), `CellPositionDto(Row, Column)`, `PlacedMarkDto(Row, Column, Mark)`.
- `PuzzleDto(Id, Fingerprint, Status, Algorithm, Size, Regions, Marks, Cats, CreatedAt, SolvedAt, SolveDurationMs, FromCache)`. `Status` is the enum **name** (`"Solved"`, …).
- `SolverAlgorithmsDto(Default, Algorithms)` with `SolverAlgorithmDto(Id, DisplayName)`. `SolvePuzzleCommand` takes an optional `Algorithm`; null uses the configured default.

### 4.3 `PuzzleMapper`
- `ToBoard(regions)` → `new Board(...)` (validation happens there).
- `ToPlacedMarks(marks)` → `PlacedMarks` (null → `None`).
- `ToDto(puzzle, fromCache)` → `PuzzleDto` (marks sorted, cats from the solution, duration in ms).

### 4.4 `SolvePuzzleCommand` / `SolvePuzzleHandler`

```
HandleAsync(cmd):
  board  = ToBoard(cmd.Regions)
  marks  = cmd.RespectPlacedMarks ? ToPlacedMarks(cmd.Marks) : PlacedMarks.None
  puzzle = Puzzle.Create(board, marks, now)            // may throw → 400

  existing = repo.GetByFingerprint(puzzle.Fingerprint)
  if existing → return existing (FromCache = true)       // exact cache hit

  if !TryCompleteFromLayoutOnlyPuzzle(puzzle):           // marks-aware reuse
	  Solve(puzzle)                                      // timing via TimeProvider

  try   repo.Add(puzzle); uow.SaveChanges()
  catch DuplicatePuzzleException                         // concurrent identical request
		return repo.GetByFingerprint(...) (FromCache = true)

  return puzzle (FromCache = reused-from-layout ? true : false)
```

`TryCompleteFromLayoutOnlyPuzzleAsync` runs when marks are respected and the **same layout without marks** is already stored:
- If the stored layout is unsolvable, the marked puzzle is unsolvable too, without running the solver.
- If the stored solution agrees with the marks, it is reused (duration 0).
- Otherwise the solver runs with the marks.

### 4.5 Queries
- `GetPuzzleByIdHandler` → `PuzzleDto?`
- `GetPuzzleHistoryHandler`: `DefaultCount = 20`, `MaxCount = 100`. The count is clamped to `[1, 100]`, newest first.
- `GetPuzzleTraceHandler` → `SolverTraceDto?`: deterministic solver → regenerate with `SolverTraceGenerator`; otherwise load the stored trace, or regenerate it (`IsRegenerated = true`) if it is missing.
- `SolvePuzzleHandler` records a trace during the real solve only for non-deterministic traceable solvers and, after the puzzle is saved, hands it to `ITraceWriteQueue` (fire-and-forget; cache hits enqueue nothing).

### 4.6 Abstractions
- `IUnitOfWork.SaveChangesAsync`: must throw `DuplicatePuzzleException` on a fingerprint unique-index violation.
- `DuplicatePuzzleException`.

### 4.7 Screenshots
- **Port** `IGridImageRecognizer.RecognizeAsync(Stream image, PixelRectangle? crop = null, CancellationToken)` → `GridRecognition`.
- `GridRecognition(ImageWidth, ImageHeight, GridBounds, Regions, Marks, Warnings, RegionColors)`. Regions are numbered 0..N-1 by first appearance. `RegionColors` holds one average `#rrggbb` per region id (`null` for a region without cells).
- `RecognizedMark(Row, Column, CellMark)`, `PixelRectangle(X, Y, Width, Height)` in **source pixels**.
- `ImageRecognitionException`: unreadable image, no board, board too small → HTTP 422.
- `AnalyzeScreenshotCommand(Stream Image, PixelRectangleDto? Crop)` → `AnalyzeScreenshotHandler` → `ScreenshotAnalysisDto(ImageWidth, ImageHeight, GridBounds, Size, Regions, Marks, IsValidBoard, Warnings, RegionColors)`. The handler tries `new Board(regions)`. If that fails it sets `IsValidBoard = false` and adds the domain message to `Warnings`. It **never stores anything**. `RegionColors` is passed through so the Web board keeps the screenshot colors; `BoardEditor` accepts only `#rrggbb` values and falls back to the palette otherwise. Colors are not stored with puzzles.

---

## 5. Infrastructure layer (`SudokuBreaker.Infrastructure`)

### 5.1 DI – `AddInfrastructure(IConfiguration)`
- Requires the `ConnectionStrings:SudokuBreaker` connection string (throws if missing).
- `SudokuBreakerDbContext` (SQLite), `IUnitOfWork` → the same scoped DbContext, `IPuzzleRepository` → `PuzzleRepository`.
- `IGridImageRecognizer` → `ImageSharpGridRecognizer` (**singleton**, stateless).
- `ISolverTraceRepository` → `SolverTraceRepository` (table `PuzzleTraces`, PK/FK `PuzzleId` with cascade delete, steps stored as compact JSON `[kind,row,column,reason]` in `StepsJson`).
- `ITraceWriteQueue` → `ChannelTraceWriteQueue` (bounded 64, `DropWrite`) drained by the hosted `TraceWriterService`, which saves each trace in its own scope and skips duplicates. A dropped or failed write only means the trace is regenerated later.
- `MigrateDatabaseAsync(IServiceProvider)`: called by the API at startup.

### 5.2 Persistence
- **`SudokuBreakerDbContext`**: `DbSet<Puzzle> Puzzles`. It implements `IUnitOfWork` and converts `DbUpdateException` with `SqliteException.SqliteErrorCode == 19` (constraint) into `DuplicatePuzzleException`.
- **`PuzzleConfiguration`** maps the aggregate to one table, `Puzzles`:

| Column | Type | Mapping |
|---|---|---|
| `Id` | TEXT PK | Guid, never generated by the DB |
| `Fingerprint` | TEXT(64) fixed, **unique index** | `BoardFingerprint` ↔ string |
| `BoardJson` | TEXT | `PuzzleJson.FromBoard/ToBoard` → `[[0,0,1,...],...]` |
| `MarksJson` | TEXT | `[{row,column,mark}]` |
| `SolutionJson` | TEXT null | `[[row,col],...]` → `Solution.Restore` |
| `Status` | TEXT(16) | enum name |
| `Algorithm` | TEXT(64) | `SolverAlgorithm` ↔ id string |
| `CreatedAt` | INTEGER, indexed | `DateTimeOffsetToBinaryConverter` (sortable in SQLite) |
| `SolvedAt` | INTEGER null | same |
| `SolveDuration` | INTEGER null | ticks |

- **Why JSON columns?** The board, marks and solution are value objects that are always read and written whole with the aggregate. JSON keeps a single table and avoids child tables while preserving the domain model.
- **`PuzzleRepository`**: plain EF queries. `GetRecentAsync` uses `AsNoTracking` + `OrderByDescending(CreatedAt)`.
- **Migration** `20261007071358_InitialCreate` creates the table and the `IX_Puzzles_Fingerprint` (unique) and `IX_Puzzles_CreatedAt` indexes. `AddSolverAlgorithm` adds the required `Algorithm` column (existing rows default to `backtracking-mrv`; their v1 fingerprints simply no longer match new v2 lookups).

### 5.3 Image processing pipeline (`ImageProcessing/`)

```
Stream ─► ImageSharp decode (Rgba32) ─► reject > 40 MP
	   ─► downscale so max side ≤ 1600 (ratio kept; crop scaled with it)
	   ─► Picture (flattened RGB arrays; alpha blended onto white)
	   ─► board rect = crop ? clamp(crop) : BoardLocator.Locate()
	   ─► GridDetector.Detect()  → N + column/row boundaries + confidence
	   ─► per cell: RegionClusterer.SampleCellRgb (edge band median)
	   │            → LabColor  → colors[N,N]
	   │            → MarkClassifier.Classify(cell, background=edge RGB)
	   ─► RegionClusterer.Cluster(colors, N) → regions + warnings
	   ─► GridRecognition (bounds mapped back to source pixels)
```

| Component | Responsibility | Key constants |
|---|---|---|
| `Picture` | Fast pixel access (separate R/G/B arrays), `Luminance`, `Difference`, alpha flattening | — |
| `PixelRect` | Internal rectangle with `Right`/`Bottom` | — |
| `LabColor` | sRGB → linear → XYZ (D65) → CIE L\*a\*b\*; Euclidean ΔE | — |
| `BoardLocator` | Downsample (~300 px side), estimate the background from the frame edges, mark "board-colored" blocks (saturated, or clearly different from the background), dilate, find the largest roughly square connected blob, refine the edges | `TargetSide=300`, `MinSquareness=0.7`, `MinFill=0.5`, `MinBlocks=10` |
| `GridDetector` | For each N in 5..12, score the luminance contrast between the expected grid lines/gaps and the cell centers. Pick the best N and the line positions | `MinSize=5`, `MaxSize=12`, `LineThreshold=18` |
| `RegionClusterer` | `SampleCellRgb`: per-channel median over a band 12–28 % in from the cell edges (avoids gaps and the icons in the center). `Cluster`: average-linkage agglomerative clustering down to exactly N groups, renumbered by first appearance | `MergeWarningDistance=12`, `SimilarColorDistance=10` (ΔE) |
| `MarkClassifier` | Looks at the cell center (20 % margin). Dark = luma < min(110, bg−60); white = luma > max(220, bg+20). **Cat**: white share ≥ 15 % and dark share ≥ 3 %. **Cross**: dark share ≥ 5 %, white ≤ 5 %, ≥ 60 % of the dark pixels on the diagonals (band 14 % of the cell) | `CatWhiteShare=0.15`, `CatDarkShare=0.03`, `CrossDarkShare=0.05`, `CrossWhiteLimit=0.05`, `CrossDiagonalShare=0.6` |
| `ImageSharpGridRecognizer` | Runs the whole pipeline, handles crop clamping and scaling, maps ImageSharp decode errors to `ImageRecognitionException`, adds a low-confidence warning | `MaxAnalysisSide=1600`, `MaxPixels=40_000_000`, `MinCropSide=40`, `LowConfidence=0.15` |

> ⚠️ **Note:** the game draws **white** crosses (see the README screenshots), but `MarkClassifier` looks for **dark** diagonals, which matches the synthetic test images. Check real screenshots and extend the classifier to handle white crosses (bright diagonals with little dark content). See DEVELOPER.md known issues 3–4.

---

## 6. API layer (`SudokuBreaker.API`)

### 6.1 `Program.cs` pipeline
1. `AddControllers` + `JsonStringEnumConverter` (enums travel as strings).
2. `AddOpenApi` (mapped in Development only, `/openapi/v1.json`).
3. `AddProblemDetails` + `DomainExceptionHandler` + `ImageRecognitionExceptionHandler`.
4. CORS policy `"Web"` from `Cors:AllowedOrigins`.
5. `AddApplication()` + `AddInfrastructure(config)`.
6. `MigrateDatabaseAsync()` **before** serving requests.
7. `UseExceptionHandler` → `UseStatusCodePages` → (OpenAPI) → `UseHttpsRedirection` → `UseCors("Web")` → `MapControllers`. There is no authentication/authorization middleware (see DEVELOPER.md §9).

### 6.2 `PuzzlesController` (`api/puzzles`)

| Verb | Route | Body / query | Responses |
|---|---|---|---|
| POST | `solve` | `SolvePuzzleCommand` JSON (optional `algorithm`) | 200 `PuzzleDto` (solved) · 422 `PuzzleDto` (unsolvable) · 400 ProblemDetails (also for an unknown/disabled algorithm) |
| GET | `algorithms` | — | 200 `SolverAlgorithmsDto` (default + enabled algorithms) |
| GET | `{id:guid}` | — | 200 `PuzzleDto` · 404 |
| GET | `{id:guid}/trace` | — | 200 `SolverTraceDto` (`puzzleId`, `size`, `totalSteps`, `isTruncated`, `isRegenerated`, `steps[{kind,row,column,reason?}]`) · 404 · 400 |
| GET | `history` | `count` (default 20, clamped 1–100) | 200 `PuzzleDto[]` |

Handlers are injected per action with `[FromServices]`.

### 6.3 `ScreenshotsController` (`api/puzzles/analyze`)
- `multipart/form-data`: `image` (IFormFile), plus optional `cropX`, `cropY`, `cropWidth`, `cropHeight`. All four or none; X and Y ≥ 0; width and height > 0.
- `MaxUploadBytes = 10_485_760`. The request size limit is that plus 64 KB.
- Allowed content types: `image/png`, `image/jpeg`, `image/webp`, `image/bmp`, `image/gif`.
- 200 `ScreenshotAnalysisDto` · 400 (no image / bad crop) · 413 · 415 · 422 (via handler).

### 6.4 Error handling

| Exception | Status | ProblemDetails |
|---|---|---|
| `DomainException` (+ subclasses) | 400 | title "The puzzle is invalid", detail = message, `type` = exception name, extension `conflictingCells: [{row, column}]` for `InvalidPlacedMarksException` |
| `ImageRecognitionException` | 422 | title "The screenshot could not be analyzed" |
| Model binding / validation | 400 | standard `ValidationProblemDetails` (`errors`) |
| Anything else | 500 | default ProblemDetails |

### 6.5 `SudokuBreaker.API.http`
Manual request samples: level 337 solve, solve with marks, conflicting marks (400), unsolvable (422), history, by id.

---

## 7. Web layer (`SudokuBreaker.Web`)

### 7.1 Startup (`Program.cs`)
- `AddRazorComponents().AddInteractiveServerComponents()`.
- `AddHttpClient<PuzzleApiClient>` with `BaseAddress = Api:BaseUrl` (required).
- Standard pipeline: exception handler/HSTS (non-Development), `UseStatusCodePagesWithReExecute("/not-found")`, HTTPS redirection, antiforgery, `MapStaticAssets`, `MapRazorComponents<App>().AddInteractiveServerRenderMode()`.

### 7.2 API client (`Api/`)
`SolvePuzzleRequest` (optional `Algorithm`), `PuzzleResponse` (with `Algorithm`, `IsSolved`/`IsUnsolvable`), `SolverAlgorithms`/`SolverAlgorithmOption` (with `DisplayNameOf`), `PixelRectangle`
- **`PuzzleApiClient`**: JSON with `JsonSerializerDefaults.Web` + string enums.
  - `SolveAsync`: 200 and 422 → `Success(puzzle)`. Other statuses → `Failure(ApiProblem)`, with a generic fallback when the body isn't JSON.
  - `GetByIdAsync`: 404 → null.
  - `GetHistoryAsync(count = 20)`.
  - `GetAlgorithmsAsync()`: `GET api/puzzles/algorithms`.
  - `GetTraceAsync(id)`: `GET api/puzzles/{id}/trace`; 404 → null, other errors → `TraceOutcome.Failure`.
  - `AnalyzeAsync(stream, fileName, contentType, crop?)`: builds multipart content, adds the crop fields with the invariant culture, and returns `AnalyzeOutcome`.

### 7.3 Board editing (`Board/`)
- **`EditorTool`**: `Paint`, `Cat`, `Cross`, `Erase`.
- **`BoardEditor`** (presentation model):
  - `MinSize=5`, `MaxSize=12`, `DefaultSize=9`. `Reset(size)` gives one region per row, which is always a valid starting board, and clears any screenshot colors.
  - `Load(regions, marks?, regionColors?)` remaps any region ids to palette indexes `0..N-1`, validates that the matrix is square, and keeps valid `#rrggbb` screenshot colors per region (`ColorOf`/`NameOf` fall back to `RegionPalette` when none are loaded or an entry is missing/invalid).
  - `Apply(row, col)` applies the current tool (cat and cross **toggle**). `ApplyDrag` applies **only** Paint and Erase, so dragging never toggles marks. Any change clears the shown solution and conflicts.
  - `Validate()` warns about unused palette colors (regions with 0 cells).
  - `ToRequest()` → `SolvePuzzleRequest`. Marks are included only if `RespectPlacedMarks` is set. `Algorithm` is sent when set (blank → null, so the API uses its default).
  - `ShowSolution`, `ShowConflicts`, `ClearResult`, `IsSolutionCat`, `IsConflict`, `CellCount`, `HasMarks`.
- **`RegionPalette`**: 12 named colors matching the game (Purple `#9b7ad8`, Yellow `#e5bc4b`, Coral `#d87373`, Pink `#ea86b6`, Green `#aed992`, Orange `#fcaa6c`, Sky `#a7bfd9`, Blue `#5d78b4`, Teal `#4ab7b3`, Blush `#f8b4d0`, Lavender `#c9b6ea`, Sand `#d9b99b`). Indexes wrap around.

### 7.4 Components
| Component | Route / role | Notes |
|---|---|---|
| `App.razor` | Root document | Bootstrap (`bootstrap.min.css` only), `app.css`, scoped styles bundle, `favicon.svg`, `ReconnectModal`, `blazor.web.js`. |
| `Routes.razor` | Router | `MainLayout` default. |
| `Layout/MainLayout`, `NavMenu` | Shell | Nav links: **Solve** (`/`), **History** (`/history`). |
| `Pages/Home.razor` | `/` – Board editor, screenshot import & solve | Size selector, tool buttons, region swatches, "Respect marks" checkbox, algorithm dropdown (shown when more than one algorithm is enabled), **Solve**, status and warnings (including the algorithm used), and a link to simulate the solver. |
| `Pages/History.razor` | `/history` – Recent puzzles | Last 50 puzzles: time, algorithm, size, status badge, marks, solve ms, details and simulation links. |
| `Pages/PuzzleDetails.razor` | `/puzzles/{id}` – Stored puzzle | Read-only board with solution, metadata (algorithm, fingerprint, timings, whether marks were respected) and a link to simulate the solver. |
| `Pages/Simulate.razor` | `/puzzles/{id}/simulate` – Solver replay | Play/pause/step/scrub controls, speed and detail selectors, reason style, learning mode, blocker highlight, path list and counters. |
| `Board/BoardGrid.razor` | Board renderer | Rounded tiles with gaps on a white card. Inline SVG **cat** (tuxedo face) and white **cross**. Conflict outline. Mouse down/enter/up for painting. CSS var `--board-size` sizes the cells. |
| `Board/ImageCropper.razor` | Screenshot preview & manual crop | Wraps `wwwroot/js/cropper.js`, shows the auto-detected or user-dragged rectangle in source pixels, and disposes its JS references on teardown. |
| `Pages/Error`, `NotFound`, `Layout/ReconnectModal` | Error page (non-Development, shows the request ID), 404 page (`/not-found`) and the Blazor Server reconnect dialog | Error and NotFound link back to the solver and history. |

### 7.5 Solver simulation
- **`Simulation/SimulationPlayer`** (unit-tested): filters steps by `SimulationDetail` (`AllChecks` / `DecisionsOnly`), `SeekTo`/`StepForward`/`StepBack` apply or undo steps, `Tick(elapsed)` advances `StepsPerSecond` (1–5,000, several steps per frame at high speed), keeps the position when the detail changes, and exposes `TruncationMessage` at the end of a truncated trace.
- **`Simulation/SearchPath`, `ExclusionMap`, `SearchStatistics`, `StepNarrator`** (unit-tested, Web only): `SearchPath` tracks givens, numbered cats and attempts abandoned at the current depth with an undo log; `ExclusionMap` yields a `CellCross` per cell, either faint (calculated from the cats: row, column, region, touching) or checked (a solver rejection, kept until its blocking cat is backtracked), plus the blocker's zone; `SearchStatistics` gives cumulative counters per trace position; `StepNarrator` produces step text and tooltips. The player also has an optional learning mode that pauses after placements, backtracks and dead ends, and `SeekToStep`. Givens come from the puzzle marks, so no backend change is needed.
- **`Pages/Simulate.razor`** (`/puzzles/{id}/simulate`): loads the puzzle and trace, drives the player with a 50 ms `PeriodicTimer` that is cancelled on pause, navigation and disposal. It adds the reason style, learning mode and blocker switches, counters, a clickable path and a legend.
- **`Board/SimulationBoard.razor`**: renders regions, crosses, cats and the current step highlight; **`Board/CatIcon.razor`** is shared with `BoardGrid` (parents style it through `::deep .cat`).
- History cards and the puzzle details page link to the simulation.

### 7.6 `wwwroot/js/cropper.js`
- State is kept per container in a `WeakMap`.
- `init(container, image, dotNet)` attaches pointer handlers. Dragging only works while the container has the class `enabled`.
- Converts client coordinates → displayed image coordinates → **natural (source) pixels** using `naturalWidth/Height`.
- Ignores selections ≤ 10 px. On pointer-up it calls `dotNet.invokeMethodAsync('OnCropChanged', x, y, w, h)`.
- `preview(input, image)` uses `URL.createObjectURL` (and revokes the previous URL). `setRect` draws a source-pixel rectangle. `dispose` removes the handlers.

### 7.7 Styling
- `BoardGrid.razor.css`: game look (white card, rounded tiles, gaps, centered SVG icons, pop animation for solved cats).
- `ImageCropper.razor.css`: preview limits and a dashed blue selection box. `::deep` is needed because the box is created by JS and doesn't get the scoped-CSS attribute.
- `Home.razor.css`: two-column layout and palette swatches.

---

## 8. Testing

### 8.1 Overview

| Project | Tests | Focus | Technique |
|---|---|---|---|
| `SudokuBreaker.Domain.Tests` | 101 | Board/marks/solution invariants, algorithm ids, algorithm-aware fingerprint, aggregate status changes, shared contract and trace recording run against every solver, cancellation | Pure unit tests. `TestBoards` (Level 337 9×9, `Unsolvable5x5`, `FromLetters`, `AssertFollowsRules`) |
| `SudokuBreaker.Application.Tests` | 53 | Solve/query/trace/analyze handlers, cache & layout reuse, `SolverCatalog` options & resolution | Fakes (`FakePuzzleRepository`, `FakeSolverTraceRepository`, `FakeUnitOfWork`, `FakeTraceWriteQueue`, `FixedTimeProvider`, `CountingSolver`) |
| `SudokuBreaker.Infrastructure.Tests` | 25 | End-to-end image recognition, trace queue & background writer | `ScreenshotBuilder` draws synthetic game screenshots (header, background, regions, gaps, cats, crosses, scaling, JPEG). Optional real fixture |
| `SudokuBreaker.Web.Tests` | 57 | `BoardEditor` behavior, `SimulationPlayer` & explanation models (`SearchPath`, `ExclusionMap`, `SearchStatistics`, `StepNarrator`), `PuzzleApiClient` HTTP contract | `StubHandler : HttpMessageHandler` captures requests and returns canned responses |
| **Total** | **236** | | xUnit 2.9.3 |

### 8.2 Scenarios covered

**Domain**
- `BoardTests`: level 337 has 9 regions; regions are ordered by first appearance; size out of range; non-square row; wrong region count; negative id; `ToArray`; `RegionAt` outside the board.
- `PlacedMarksTests`: `None` is skipped; cat and cross on the same cell; touching cats report both cells; shared row, column or region; mark outside the board; valid marks.
- `BoardFingerprintTests`: lower-case SHA-256 hex; renumbered regions give the same hash; a different layout gives a different hash; marks change the hash; empty marks equal layout-only; mark order is ignored; cat vs cross on the same cell differ; a different algorithm gives a different hash; a missing algorithm throws; `FromString` round trip and invalid input.
- `SolverAlgorithmTests`: valid ids are accepted, malformed or empty ids are rejected, equality is by value.
- `MeowBreakerSolverContractTests`: the same theories run against every solver (`backtracking-mrv`, `row-by-row`): level 337 follows all rules, given cats are kept, crossed cells are never used, a region whose only cell is crossed → null, unsolvable → null, conflicting givens throw, cancellation throws; algorithm ids are distinct and display names are set.
- `PuzzleTests`: creation status, algorithm and fingerprint; missing algorithm throws; conflicting marks; `MarkSolved` timing; solving twice; a solution that breaks the marks; unsolvable; `Solution.Create` with touching cats.
- `BacktrackingMeowBreakerSolverTests`: level 337 follows all rules; single-cell region; given cats reproduce the solution; crossed cells are never used; a region whose only cell is crossed → null; a given cat outside every solution → null; conflicting givens throw; unsolvable → null; cancellation throws.

**Application**
- `SolvePuzzleHandlerTests`: solved DTO; saved once; respected marks are kept and fingerprinted; ignored marks; marks with no solution → unsolvable; unsolvable board is stored; conflicting marks throw and nothing is saved; invalid or missing regions throw; no algorithm uses the default and returns it; a disabled algorithm throws and nothing is saved.
- `SolvePuzzleHandlerCacheTests`: second identical call does not solve again; renumbered colors hit the cache; unsolvable is cached; marks that agree with a stored layout reuse it; disagreeing marks are solved again; stored layout unsolvable → marked puzzle unsolvable without solving; concurrent duplicate save → stored puzzle returned; the same board with another algorithm is solved and stored separately; a stored layout from another algorithm is not reused for marked puzzles.
- `SolverCatalogTests`: empty options enable all and default to the first; options filter, order and set the default; unknown enabled id, default not enabled and duplicate registrations throw; resolving null returns the default, an enabled id returns that solver, a disabled id throws.
- `PuzzleQueryHandlerTests`: by id found or unknown; history newest first; count clamped.
- `AnalyzeScreenshotHandlerTests`: crop forwarded and regions/marks/colors mapped; null crop; invalid layout flagged with a warning.

**Infrastructure** (`ImageSharpGridRecognizerTests`)
- Level 337 layout, bounds and average `#rrggbb` region colors; icons don't affect region colors; board size detected for several N (theory); a large phone screenshot downscaled and JPEG-compressed; non-seekable streams; non-images rejected; images without a board rejected; cats and crosses detected; marks in a downscaled JPEG; empty board has no marks; crop used instead of detection; crop in source pixels for downscaled images; crop outside the image rejected; real level 337 fixture (optional).

**Web**
- `BoardEditorTests`: a new board is valid; unsupported sizes are rejected; painting away a region reports the missing color; the cat tool toggles and drag doesn't; the request includes marks only when respected; the request carries the selected algorithm (blank → null); editing clears the solution; `Load` remaps ids, restores marks and applies screenshot `#rrggbb` colors (falling back to the palette on reset or invalid values); non-square input is rejected; conflicts are shown and cleared by edits.
- `PuzzleApiClientTests`: marks and the selected algorithm are sent as strings and the response algorithm is read; `GetAlgorithmsAsync` reads the default and options; 422 is treated as unsolvable; ProblemDetails with conflicting cells; non-JSON error fallback; 404 → null; history count; multipart analyze; crop fields; analyze problem.

### 8.3 Running tests

```powershell
dotnet test SudokuBreaker.slnx                                   # all
dotnet test tests/SudokuBreaker.Domain.Tests                     # one project
dotnet test SudokuBreaker.slnx --filter "FullyQualifiedName~Solver"
dotnet test SudokuBreaker.slnx --collect:"XPlat Code Coverage"   # coverlet
```

### 8.4 Gaps (not covered yet)
- No API integration tests (`WebApplicationFactory`) for status codes, multipart limits, ProblemDetails shape or migrations.
- No EF/SQLite repository tests (unique-index → `DuplicatePuzzleException`, JSON round trip).
- No Blazor component tests (bUnit) for `Home`, `BoardGrid` or `ImageCropper`, and no browser/E2E tests (Playwright) for `cropper.js`.
- No real-screenshot corpus. White crosses aren't covered.
- No solver performance or benchmark tests for worst-case 12×12 boards.

### 8.5 Writing new tests – conventions
- Use xUnit `[Fact]`/`[Theory]` with the global `using Xunit`.
- Domain/Application method names use `Method_Scenario_Expectation`. Infrastructure/Web use sentence-style names (`Detects_cats_and_crosses`). Match the file you are editing.
- Use `TestBoards` for fixtures. Don't hard-code new 9×9 boards when Level337 or `FromLetters` will do.
- For time, use `FixedTimeProvider`. For persistence, use `FakePuzzleRepository`. For HTTP, use `StubHandler`. For images, use `ScreenshotBuilder` (set `Cats`/`Crosses`, scale, JPEG).

---

## 9. End-to-end request flows

### Solve
```
User clicks Solve
 → Home.razor: _editor.Validate(); Api.SolveAsync(_editor.ToRequest())
 → POST /api/puzzles/solve
 → PuzzlesController.Solve → SolvePuzzleHandler
	 → Board/PlacedMarks/Puzzle (validation)
	 → repo by fingerprint (cache) → layout reuse → solver
	 → repo.Add + uow.SaveChanges (unique fingerprint)
 → 200/422 PuzzleDto | 400 ProblemDetails
 → PuzzleApiClient → SolveOutcome
 → Home: ShowSolution / ShowConflicts / message
```

### Analyze screenshot
```
User picks a file (≤10 MB)
 → Home buffers bytes, ImageCropper.ShowAsync(input) previews it
 → Api.AnalyzeAsync(bytes, name, type, manual ? crop : null)
 → POST /api/puzzles/analyze (multipart)
 → ScreenshotsController (size/type/crop checks) → AnalyzeScreenshotHandler
	 → ImageSharpGridRecognizer pipeline → Board validity → DTO
 → Home: _editor.Load(regions, marks); show warnings; draw detected bounds
User switches to Manual crop and drags → OnCropChanged → re-analyze with crop
```
