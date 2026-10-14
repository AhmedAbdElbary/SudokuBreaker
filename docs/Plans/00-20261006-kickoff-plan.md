# MeowBreaker Solver (SudokuBreaker) – Phased DDD Implementation

> **Status:** all phases complete. This is the original plan, updated to match what was actually built.
> **Related:** [README.md](../../README.md) · [DEVELOPER.md](../DEVELOPER.md) · [ARCHITECTURE.md](../ARCHITECTURE.md) · [AGENTS.md](../../AGENTS.md)

## Understanding
Build a website for solving MeowBreaker. The user uploads a screenshot, optionally crops it by hand, and can choose whether cats/X marks already in the screenshot are kept. The server finds the color regions and the cell marks, and the user can fix them in an editable grid before solving. The backend places the cats (one per row, column and region, never touching, including diagonally). Results are stored in SQLite and looked up by a SHA-256 fingerprint of the board, so a puzzle seen before is not solved again. The work is split into phases; each phase ends with a usable, tested result.

## Assumptions
- Keep the existing SudokuBreaker.* projects and SudokuBreaker.slnx. All projects target net10.0. Domain has no NuGet packages.
- The grid is N x N with N regions, where N is between 5 and 12.
- Image processing runs on the server with SixLabors.ImageSharp (pinned to 3.1.12 for licensing reasons). The UI is the existing Blazor Web project, which calls the API through a typed HttpClient, with CORS enabled.
- Tests use xUnit in four projects: tests/SudokuBreaker.Domain.Tests, Application.Tests, Infrastructure.Tests and Web.Tests.

## Approach
**Phase 1 – Domain core and solver**
- Output: a tested domain library that solves level 337 from a hand-written matrix.
- Value objects: CellPosition, RegionId, CellMark (None/Cat/Crossed), Board, PlacedMarks, Solution.
- BoardFingerprint: renumber regions in order of first appearance (row by row), add the marks when they are respected, then SHA-256 to a hex string.
- Puzzle aggregate and PuzzleStatus. Domain exceptions: InvalidBoardException, InvalidPlacedMarksException, InvalidSolutionException.
- IMeowBreakerSolver, implemented as BacktrackingMeowBreakerSolver (occupancy arrays, tries the most constrained region first, honors given marks).
- IPuzzleRepository interface.
- Remove the draft SudokuCell, SudokuGrid and SudokuCellContent classes.

**Phase 2 – Application and API (board entered as JSON)**
- Output: POST /api/puzzles/solve, testable through OpenAPI or an .http file.
- SolvePuzzleCommand/SolvePuzzleHandler and DTOs. AddApplication() DI registration.
- PuzzlesController, ProblemDetails error handling (invalid board or marks → 400, unsolvable → 422), CORS.
- Remove the WeatherForecast template.

**Phase 3 – Persistence and SHA-256 cache**
- Output: solving the same board twice returns FromCache = true, and history endpoints work.
- EF Core SQLite SudokuBreakerDbContext. PuzzleConfiguration maps Board, Marks and Solution to JSON columns and adds a unique index on Fingerprint (char(64)).
- PuzzleRepository with GetByFingerprintAsync, plus IUnitOfWork.
- Handler: check the cache first. If marks are given, also try the fingerprint of the board without marks and reuse that solution if it fits the marks.
- If two identical requests save at once and hit the unique index (DuplicatePuzzleException), read back the saved row.
- GetPuzzleById and GetPuzzleHistory queries; InitialCreate migration (applied at startup); AddInfrastructure().

**Phase 4 – Blazor UI with manual board entry**
- Output: a usable website without screenshots.
- PuzzleApiClient and PuzzleApiModels (Web keeps its own copies of the API models).
- BoardEditor (testable state: size, region painting, mark toggling, conflicts) and BoardGrid component; RegionPalette for colors.
- "Respect existing cats/X marks" checkbox.
- Solution shown on the board, plus a "from history" badge.
- Home (solve) page, History page and PuzzleDetails page. Update NavMenu and remove the Counter/Weather template pages.

**Phase 5 – Screenshot recognition (auto-detect)**
- Output: upload a screenshot, check the detected grid, then solve.
- IGridImageRecognizer port and AnalyzeScreenshot handler.
- ImageSharpGridRecognizer, built from Picture, BoardLocator, GridDetector and RegionClusterer:
  - find the grid area;
  - find the cell edges and N;
  - read each cell's color from the edge of the cell (not the middle);
  - group colors in Lab color space into N regions.
- POST /api/puzzles/analyze via ScreenshotsController (multipart, with an upload size limit); recognition errors map to ProblemDetails.
- Home page: InputFile upload that fills in the board editor.
- Tests use generated screenshots (ScreenshotBuilder); real screenshots can be added to Infrastructure.Tests/Fixtures.

**Phase 6 – Manual crop and detecting existing marks**
- Output: the full feature set.
- AnalyzeScreenshot takes an optional crop rectangle in source-image pixels. When given, the recognizer crops to it and skips grid detection.
- MarkClassifier classifies each cell as None, Cat (a black-and-white face) or Crossed (dark diagonal strokes).
- ImageCropper Blazor component: a custom JS module (wwwroot/js/cropper.js) where the user drags a rectangle on the preview. Auto/Manual toggle and a Re-analyze button.
- Detected marks are shown in the board editor, and the respect-marks option is passed through to solving.

**Phase 7 – Game-like board styling (added after the original plan)**
- Output: the board looks like the game.
- Game-like region palette, white rounded board card, colored rounded tiles with gaps.
- Hand-drawn SVG cat and a centered, thick, rounded white SVG cross, with a small pop animation.

**Phase 8 – Documentation and cleanup (added after the original plan)**
- README.md (public), docs/DEVELOPER.md (setup, operations, known issues), docs/ARCHITECTURE.md (code walkthrough and tests), AGENTS.md (AI-agent instructions) and this plan in docs/.
- Removed leftover empty `.new` files.

## Key Files
- SudokuBreaker.Domain/Models/*, Services/Solvers/BacktrackingMrv/BacktrackingMeowBreakerSolver.cs, Models/BoardFingerprint.cs
- SudokuBreaker.Application/Puzzles/* (Commands, Queries, Dtos, PuzzleMapper), Screenshots/*, Abstractions/*
- SudokuBreaker.Infrastructure/Persistence/*, ImageProcessing/* (ImageSharpGridRecognizer, BoardLocator, GridDetector, RegionClusterer, MarkClassifier, Picture)
- SudokuBreaker.API/Controllers/PuzzlesController.cs, ScreenshotsController.cs, Program.cs
- SudokuBreaker.Web/Components/Pages/Home.razor, History.razor, PuzzleDetails.razor
- SudokuBreaker.Web/Components/Board/BoardGrid.razor, ImageCropper.razor; Board/BoardEditor.cs, RegionPalette.cs; Api/PuzzleApiClient.cs; wwwroot/js/cropper.js

## Risks & Open Questions
- Similar region colors may be merged. Grouping into exactly N regions plus manual correction reduces this.
- Detecting cats and X marks depends on the game's visual style. The real game draws **white** crosses, while MarkClassifier looks for dark ones; it is only validated on synthetic screenshots. The user can correct marks by hand.
- If the existing marks break the rules, the API returns 400 with the conflicting cells.
- See [DEVELOPER.md §8–9](../DEVELOPER.md) for the full list

**Progress**: 100% [██████████]

**Last Updated**: 2026-10-07

## Plan Steps
- ✅ **Phase 1: Retarget Domain/Application to net10.0, wire project references and remove draft SudokuCell/SudokuGrid/SudokuCellContent**
- ✅ **Phase 1: Create Domain value objects (CellPosition, RegionId, CellMark, Board, PlacedMarks, Solution, BoardFingerprint)**
- ✅ **Phase 1: Create Puzzle aggregate, PuzzleStatus, domain exceptions and IPuzzleRepository**
- ✅ **Phase 1: Implement BacktrackingMeowBreakerSolver with givens support**
- ✅ **Phase 1: Create Domain.Tests (Board validation, fingerprint canonicalization, solver on level 337, givens/conflicts) and run them**
- ✅ **Phase 2: Create Application DTOs, SolvePuzzle handler and AddApplication DI**
- ✅ **Phase 2: Replace API template with PuzzlesController solve endpoint, ProblemDetails, CORS and .http sample**
- ✅ **Phase 2: Create Application.Tests for SolvePuzzle handler and run build/tests**
- ✅ **Phase 3: Implement EF Core SQLite DbContext, PuzzleConfiguration (JSON + unique Fingerprint index), repository and migration**
- ✅ **Phase 3: Add fingerprint cache lookup, race handling, GetById/History queries and endpoints; extend tests**
- ✅ **Phase 4: Add PuzzleApiClient, BoardEditor and BoardGrid in Blazor Web**
- ✅ **Phase 4: Add Home (solve), History and PuzzleDetails pages, update NavMenu, remove template pages and verify end-to-end**
- ✅ **Phase 5: Add IGridImageRecognizer port, AnalyzeScreenshot handler and analyze endpoint**
- ✅ **Phase 5: Implement ImageSharpGridRecognizer auto-detection and region clustering with screenshot tests**
- ✅ **Phase 5: Add screenshot upload to the Home page populating the board editor**
- ✅ **Phase 6: Add crop rectangle and cell mark classification to recognizer and analyze endpoint**
- ✅ **Phase 6: Add ImageCropper component with JS interop, Auto/Manual toggle and respect-marks option**
- ✅ **Phase 6: Run full build and all tests (108 tests passing, 0 warnings, 0 errors)**
- ✅ **Phase 7: Apply game-like board palette, rounded tiles and SVG cat/cross icons**
- ✅ **Phase 8: Write README, DEVELOPER, ARCHITECTURE and AGENTS docs; save this plan to docs/; remove leftover files**
