using System.Diagnostics;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Web.Api;
using DomainCellMark = SudokuBreaker.Domain.Models.CellMark;
using DomainCellPosition = SudokuBreaker.Domain.Models.CellPosition;
using DomainRejectionReason = SudokuBreaker.Domain.Models.Tracing.RejectionReason;
using DomainStepKind = SudokuBreaker.Domain.Models.Tracing.SolverStepKind;
using WebCellMark = SudokuBreaker.Web.Api.CellMark;
using WebCellPosition = SudokuBreaker.Web.Api.CellPosition;
using WebPixelRectangle = SudokuBreaker.Web.Api.PixelRectangle;
using WebRejectionReason = SudokuBreaker.Web.Api.RejectionReason;
using WebStepKind = SudokuBreaker.Web.Api.SolverStepKind;

namespace SudokuBreaker.Wasm.Services
{
    /// <summary>
    /// Browser-local <see cref="IPuzzleClient"/> that runs the domain solvers, trace generator,
    /// and ImageSharp screenshot recognizer directly inside WebAssembly with local storage caching.
    /// </summary>
    public sealed class BrowserPuzzleClient : IPuzzleClient
    {
        private const int MinHistoryCount = 1;
        private const int MaxHistoryCount = 100;

        private readonly SolverCatalog _solvers;
        private readonly SolverTraceGenerator _traceGenerator;
        private readonly AnalyzeScreenshotHandler _analyzeHandler;
        private readonly IPuzzleStore _store;
        private readonly TimeProvider _timeProvider;

        public BrowserPuzzleClient(
            SolverCatalog solvers,
            SolverTraceGenerator traceGenerator,
            AnalyzeScreenshotHandler analyzeHandler,
            IPuzzleStore store,
            TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(solvers);
            ArgumentNullException.ThrowIfNull(traceGenerator);
            ArgumentNullException.ThrowIfNull(analyzeHandler);
            ArgumentNullException.ThrowIfNull(store);
            ArgumentNullException.ThrowIfNull(timeProvider);

            _solvers = solvers;
            _traceGenerator = traceGenerator;
            _analyzeHandler = analyzeHandler;
            _store = store;
            _timeProvider = timeProvider;
        }

        public Uri? BaseAddress => null;

        public async Task<SolveOutcome> SolveAsync(SolvePuzzleRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            try
            {
                var board = new Board(request.Regions);
                var marks = BuildPlacedMarks(request, board);
                var solver = _solvers.Resolve(request.Algorithm);
                var fingerprint = BoardFingerprint.Compute(board, marks, solver.Algorithm);

                var cached = await _store.GetByFingerprintAsync(fingerprint.Value, cancellationToken);
                if (cached is not null)
                {
                    return SolveOutcome.Success(cached with { FromCache = true });
                }

                var createdAt = _timeProvider.GetUtcNow();
                var puzzle = Puzzle.Create(board, marks, solver.Algorithm, createdAt);
                var started = Stopwatch.GetTimestamp();
                var solution = solver.Solve(board, marks, cancellationToken);
                var duration = Stopwatch.GetElapsedTime(started);
                var solvedAt = _timeProvider.GetUtcNow();

                if (solution is not null)
                {
                    puzzle.MarkSolved(solution, duration, solvedAt);
                }
                else
                {
                    puzzle.MarkUnsolvable(duration, solvedAt);
                }

                var response = ToResponse(puzzle, fromCache: false);
                await _store.SaveAsync(response, cancellationToken);
                return SolveOutcome.Success(response);
            }
            catch (DomainException ex)
            {
                return SolveOutcome.Failure(ToProblem(ex));
            }
        }

        public Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            _store.GetByIdAsync(id, cancellationToken);

        public async Task<TraceOutcome?> GetTraceAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var stored = await _store.GetByIdAsync(id, cancellationToken);
            if (stored is null)
            {
                return null;
            }

            try
            {
                var board = new Board(stored.Regions);
                var marks = BuildPlacedMarks(stored.Marks, board);
                var algorithm = SolverAlgorithm.From(stored.Algorithm);
                var puzzle = Puzzle.Create(board, marks, algorithm, stored.CreatedAt);
                var solver = _solvers.ResolveTraceable(algorithm);
                var traced = _traceGenerator.Solve(puzzle, solver, cancellationToken);

                var steps = traced.Trace.Steps
                    .Select(s => new SolverStepResponse(
                        MapStepKind(s.Kind),
                        s.Cell.Row,
                        s.Cell.Column,
                        s.Reason == DomainRejectionReason.None ? null : MapRejectionReason(s.Reason)))
                    .ToArray();

                return TraceOutcome.Success(new SolverTraceResponse(
                    stored.Id,
                    traced.Trace.BoardSize,
                    traced.Trace.TotalSteps,
                    traced.Trace.IsTruncated,
                    IsRegenerated: false,
                    steps));
            }
            catch (DomainException ex)
            {
                return TraceOutcome.Failure(ToProblem(ex));
            }
        }

        public async Task<IReadOnlyList<PuzzleResponse>> GetHistoryAsync(int count = 20, CancellationToken cancellationToken = default)
        {
            var clamped = Math.Clamp(count, MinHistoryCount, MaxHistoryCount);
            var all = await _store.GetAllAsync(cancellationToken);
            return all.Take(clamped).ToArray();
        }

        public Task<SolverAlgorithms> GetAlgorithmsAsync(CancellationToken cancellationToken = default)
        {
            var options = _solvers.Enabled
                .Select(s => new SolverAlgorithmOption(s.Algorithm.Value, s.DisplayName))
                .ToArray();

            return Task.FromResult(new SolverAlgorithms(_solvers.Default.Algorithm.Value, options));
        }

        public async Task<AnalyzeOutcome> AnalyzeAsync(
            Stream image,
            string fileName,
            string contentType,
            WebPixelRectangle? crop = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(image);

            try
            {
                var cropDto = crop is { } c ? new PixelRectangleDto(c.X, c.Y, c.Width, c.Height) : null;
                var analysis = await _analyzeHandler.HandleAsync(new AnalyzeScreenshotCommand(image, cropDto), cancellationToken);
                var bounds = analysis.GridBounds;

                return AnalyzeOutcome.Success(new ScreenshotAnalysis(
                    analysis.ImageWidth,
                    analysis.ImageHeight,
                    new WebPixelRectangle(bounds.X, bounds.Y, bounds.Width, bounds.Height),
                    analysis.Size,
                    analysis.Regions,
                    analysis.Marks
                        .Select(m => new PlacedMark(m.Row, m.Column, (WebCellMark)m.Mark))
                        .ToArray(),
                    analysis.IsValidBoard,
                    analysis.Warnings,
                    analysis.RegionColors));
            }
            catch (ImageRecognitionException ex)
            {
                return AnalyzeOutcome.Failure(new ApiProblem
                {
                    Status = 422,
                    Title = "Could not recognize board from screenshot.",
                    Detail = ex.Message
                });
            }
            catch (DomainException ex)
            {
                return AnalyzeOutcome.Failure(ToProblem(ex));
            }
        }

        private static PlacedMarks BuildPlacedMarks(SolvePuzzleRequest request, Board board)
        {
            if (!request.RespectPlacedMarks || request.Marks is null || request.Marks.Count == 0)
            {
                return PlacedMarks.None;
            }

            return BuildPlacedMarks(request.Marks, board);
        }

        private static PlacedMarks BuildPlacedMarks(IReadOnlyList<PlacedMark> marks, Board board)
        {
            if (marks.Count == 0)
            {
                return PlacedMarks.None;
            }

            var entries = new Dictionary<DomainCellPosition, DomainCellMark>();
            foreach (var mark in marks)
            {
                if (mark.Mark == WebCellMark.None)
                {
                    continue;
                }

                entries[new DomainCellPosition(mark.Row, mark.Column)] = (DomainCellMark)mark.Mark;
            }

            var placed = new PlacedMarks(entries);
            placed.EnsureValidFor(board);
            return placed;
        }

        private static PuzzleResponse ToResponse(Puzzle puzzle, bool fromCache)
        {
            var marks = puzzle.Marks.Marks
                .OrderBy(e => e.Key.Row)
                .ThenBy(e => e.Key.Column)
                .Select(e => new PlacedMark(e.Key.Row, e.Key.Column, (WebCellMark)e.Value))
                .ToArray();

            var cats = puzzle.Solution is { } solution
                ? solution.Cats.Select(c => new WebCellPosition(c.Row, c.Column)).ToArray()
                : Array.Empty<WebCellPosition>();

            return new PuzzleResponse(
                puzzle.Id,
                puzzle.Fingerprint.Value,
                puzzle.Status.ToString(),
                puzzle.Algorithm.Value,
                puzzle.Board.Size,
                puzzle.Board.ToArray(),
                marks,
                cats,
                puzzle.CreatedAt,
                puzzle.SolvedAt,
                puzzle.SolveDuration?.TotalMilliseconds,
                fromCache);
        }

        private static ApiProblem ToProblem(DomainException ex)
        {
            IReadOnlyList<WebCellPosition>? conflicts = ex is InvalidPlacedMarksException placedEx && placedEx.ConflictingCells.Count > 0
                ? placedEx.ConflictingCells.Select(c => new WebCellPosition(c.Row, c.Column)).ToArray()
                : null;

            return new ApiProblem
            {
                Status = 400,
                Title = "Invalid puzzle input.",
                Detail = ex.Message,
                ConflictingCells = conflicts
            };
        }

        private static WebStepKind MapStepKind(DomainStepKind kind) => kind switch
        {
            DomainStepKind.Given => WebStepKind.Given,
            DomainStepKind.Candidate => WebStepKind.Candidate,
            DomainStepKind.Rejected => WebStepKind.Rejected,
            DomainStepKind.Placed => WebStepKind.Placed,
            DomainStepKind.Backtracked => WebStepKind.Backtracked,
            DomainStepKind.DeadEnd => WebStepKind.DeadEnd,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

        private static WebRejectionReason MapRejectionReason(DomainRejectionReason reason) => reason switch
        {
            DomainRejectionReason.Crossed => WebRejectionReason.Crossed,
            DomainRejectionReason.Row => WebRejectionReason.Row,
            DomainRejectionReason.Column => WebRejectionReason.Column,
            DomainRejectionReason.Region => WebRejectionReason.Region,
            DomainRejectionReason.Touching => WebRejectionReason.Touching,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
        };
    }
}
