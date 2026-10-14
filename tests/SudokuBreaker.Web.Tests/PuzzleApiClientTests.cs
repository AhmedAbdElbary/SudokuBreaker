using System.Net;
using System.Text;
using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Web.Tests
{
    public class PuzzleApiClientTests
    {
        private const string SolvedJson = """
            {"id":"6f1c0c34-0d5b-4f0a-9df4-2a0c7a9f0e11","fingerprint":"ab","status":"Solved","algorithm":"row-by-row","size":5,
             "regions":[[0,0,0,0,0],[1,1,1,1,1],[2,2,2,2,2],[3,3,3,3,3],[4,4,4,4,4]],
             "marks":[{"row":0,"column":0,"mark":"Crossed"}],
             "cats":[{"row":0,"column":1}],
             "createdAt":"2025-01-01T00:00:00+00:00","solvedAt":null,"solveDurationMs":1.5,"fromCache":true}
            """;

        [Fact]
        public async Task Solve_sends_marks_as_strings_and_reads_the_puzzle()
        {
            var handler = new StubHandler(HttpStatusCode.OK, SolvedJson);
            var client = CreateClient(handler);

            var outcome = await client.SolveAsync(new SolvePuzzleRequest(
                new[] { new[] { 0 } }, new[] { new PlacedMark(0, 0, CellMark.Cat) }, true, "row-by-row"));

            Assert.Equal("/api/puzzles/solve", handler.LastRequest!.RequestUri!.AbsolutePath);
            Assert.Contains("\"mark\":\"Cat\"", handler.LastBody);
            Assert.Contains("\"respectPlacedMarks\":true", handler.LastBody);
            Assert.Contains("\"algorithm\":\"row-by-row\"", handler.LastBody);
            var puzzle = Assert.IsType<PuzzleResponse>(outcome.Puzzle);
            Assert.True(puzzle.IsSolved);
            Assert.True(puzzle.FromCache);
            Assert.Equal("row-by-row", puzzle.Algorithm);
            Assert.Equal(new CellPosition(0, 1), Assert.Single(puzzle.Cats));
            Assert.Equal(CellMark.Crossed, Assert.Single(puzzle.Marks).Mark);
        }

        [Fact]
        public async Task Solve_treats_422_as_an_unsolvable_puzzle()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.UnprocessableEntity,
                SolvedJson.Replace("\"Solved\"", "\"Unsolvable\"")));

            var outcome = await client.SolveAsync(new SolvePuzzleRequest(new[] { new[] { 0 } }, null, false));

            Assert.True(outcome.Puzzle!.IsUnsolvable);
            Assert.Null(outcome.Problem);
        }

        [Fact]
        public async Task Solve_returns_problem_details_with_conflicting_cells()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.BadRequest, """
                {"title":"The puzzle is invalid.","detail":"Cats touch.","status":400,
                 "conflictingCells":[{"row":1,"column":1},{"row":2,"column":2}]}
                """));

            var outcome = await client.SolveAsync(new SolvePuzzleRequest(new[] { new[] { 0 } }, null, false));

            Assert.Null(outcome.Puzzle);
            Assert.Equal("The puzzle is invalid. Cats touch.", outcome.Problem!.Message);
            Assert.Equal(2, outcome.Problem.ConflictingCells!.Count);
        }

        [Fact]
        public async Task Solve_returns_a_generic_problem_for_non_json_errors()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.InternalServerError, "boom", "text/plain"));

            var outcome = await client.SolveAsync(new SolvePuzzleRequest(new[] { new[] { 0 } }, null, false));

            Assert.Equal(500, outcome.Problem!.Status);
            Assert.Contains("500", outcome.Problem.Message);
        }

        [Fact]
        public async Task GetById_returns_null_for_404()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.NotFound, ""));

            Assert.Null(await client.GetByIdAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetHistory_passes_count_and_reads_list()
        {
            var handler = new StubHandler(HttpStatusCode.OK, $"[{SolvedJson}]");
            var client = CreateClient(handler);

            var history = await client.GetHistoryAsync(7);

            Assert.Equal("?count=7", handler.LastRequest!.RequestUri!.Query);
            Assert.Single(history);
        }

        [Fact]
        public async Task Analyze_posts_multipart_image_and_reads_analysis()
        {
            var handler = new StubHandler(HttpStatusCode.OK, """
                {"imageWidth":800,"imageHeight":1200,"gridBounds":{"x":10,"y":20,"width":500,"height":500},
                 "size":5,"regions":[[0,0,1,1,2],[0,3,1,2,2],[3,3,4,4,2],[3,4,4,1,2],[3,3,4,1,1]],
                 "marks":[{"row":1,"column":2,"mark":"Cat"}],
                 "isValidBoard":true,"warnings":["check colors"],
                 "regionColors":["#9bd77a",null,"#7fd1c7","#b9a3e3","#8fb8f0"]}
                """);
            var client = CreateClient(handler);
            using var image = new MemoryStream(new byte[] { 1, 2, 3 });

            var outcome = await client.AnalyzeAsync(image, "shot.png", "image/png");

            Assert.Equal("/api/puzzles/analyze", handler.LastRequest!.RequestUri!.AbsolutePath);
            Assert.Contains("name=image", handler.LastBody);
            Assert.Contains("filename=shot.png", handler.LastBody);
            Assert.DoesNotContain("cropX", handler.LastBody);
            Assert.NotNull(outcome.Analysis);
            Assert.Equal(5, outcome.Analysis!.Size);
            Assert.Equal(500, outcome.Analysis.GridBounds.Width);
            Assert.Equal(new PlacedMark(1, 2, CellMark.Cat), Assert.Single(outcome.Analysis.Marks));
            Assert.Equal("check colors", Assert.Single(outcome.Analysis.Warnings));
            Assert.Equal(new string?[] { "#9bd77a", null, "#7fd1c7", "#b9a3e3", "#8fb8f0" }, outcome.Analysis.RegionColors);
        }

        [Fact]
        public async Task Analyze_sends_crop_fields_when_given()
        {
            var handler = new StubHandler(HttpStatusCode.OK, """
                {"imageWidth":800,"imageHeight":1200,"gridBounds":{"x":10,"y":20,"width":500,"height":510},
                 "size":5,"regions":[[0,0,1,1,2],[0,3,1,2,2],[3,3,4,4,2],[3,4,4,1,2],[3,3,4,1,1]],
                 "marks":[],"isValidBoard":true,"warnings":[]}
                """);
            var client = CreateClient(handler);
            using var image = new MemoryStream(new byte[] { 1, 2, 3 });

            await client.AnalyzeAsync(image, "shot.png", "image/png", new PixelRectangle(10, 20, 500, 510));

            foreach (var (name, value) in new[] { ("cropX", "10"), ("cropY", "20"), ("cropWidth", "500"), ("cropHeight", "510") })
            {
                Assert.Matches($"name={name}\\s+{value}", handler.LastBody);
            }
        }

        [Fact]
        public async Task Analyze_returns_problem_when_screenshot_is_rejected()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.UnprocessableEntity, """
                {"title":"The screenshot could not be analyzed.","detail":"No MeowBreaker board was found.","status":422}
                """, "application/problem+json"));
            using var image = new MemoryStream(new byte[] { 1 });

            var outcome = await client.AnalyzeAsync(image, "shot.png", "image/png");

            Assert.Null(outcome.Analysis);
            Assert.Contains("No MeowBreaker board was found.", outcome.Problem!.Message);
        }

        [Fact]
        public async Task GetAlgorithms_reads_default_and_options()
        {
            var handler = new StubHandler(HttpStatusCode.OK,
                "{\"default\":\"backtracking-mrv\",\"algorithms\":[{\"id\":\"backtracking-mrv\",\"displayName\":\"Backtracking (fewest candidates first)\"},{\"id\":\"row-by-row\",\"displayName\":\"Backtracking (row by row)\"}]}");
            var client = CreateClient(handler);

            var algorithms = await client.GetAlgorithmsAsync();

            Assert.Equal("/api/puzzles/algorithms", handler.LastRequest!.RequestUri!.AbsolutePath);
            Assert.Equal("backtracking-mrv", algorithms.Default);
            Assert.Equal(2, algorithms.Algorithms.Count);
            Assert.Equal("Backtracking (row by row)", algorithms.DisplayNameOf("row-by-row"));
            Assert.Equal("retired", algorithms.DisplayNameOf("retired"));
        }

        [Fact]
        public async Task GetTrace_reads_steps_with_string_kinds_and_reasons()
        {
            var handler = new StubHandler(HttpStatusCode.OK, """
                {"puzzleId":"6f1c0c34-0d5b-4f0a-9df4-2a0c7a9f0e11","size":5,"totalSteps":7,"isTruncated":true,"isRegenerated":false,
                 "steps":[{"kind":"Given","row":0,"column":0,"reason":null},
                          {"kind":"Rejected","row":1,"column":1,"reason":"Touching"},
                          {"kind":"Placed","row":1,"column":2,"reason":null}]}
                """);
            var client = CreateClient(handler);
            var id = Guid.Parse("6f1c0c34-0d5b-4f0a-9df4-2a0c7a9f0e11");

            var outcome = await client.GetTraceAsync(id);

            Assert.Equal($"/api/puzzles/{id}/trace", handler.LastRequest!.RequestUri!.AbsolutePath);
            var trace = Assert.IsType<SolverTraceResponse>(outcome!.Trace);
            Assert.Equal(5, trace.Size);
            Assert.Equal(7, trace.TotalSteps);
            Assert.True(trace.IsTruncated);
            Assert.Equal(3, trace.Steps.Count);
            Assert.Equal(new SolverStepResponse(SolverStepKind.Rejected, 1, 1, RejectionReason.Touching), trace.Steps[1]);
            Assert.Null(trace.Steps[2].Reason);
        }

        [Fact]
        public async Task GetTrace_returns_null_for_404()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.NotFound, ""));

            Assert.Null(await client.GetTraceAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetTrace_returns_problem_for_retired_algorithms()
        {
            var client = CreateClient(new StubHandler(HttpStatusCode.BadRequest, """
                {"title":"The puzzle is invalid.","detail":"Solver algorithm 'retired' is not supported.","status":400}
                """, "application/problem+json"));

            var outcome = await client.GetTraceAsync(Guid.NewGuid());

            Assert.Null(outcome!.Trace);
            Assert.Contains("retired", outcome.Problem!.Message);
        }

        private static PuzzleApiClient CreateClient(HttpMessageHandler handler) =>
            new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body;
            private readonly string _mediaType;

            public StubHandler(HttpStatusCode status, string body, string mediaType = "application/json")
            {
                _status = status;
                _body = body;
                _mediaType = mediaType;
            }

            public HttpRequestMessage? LastRequest { get; private set; }

            public string LastBody { get; private set; } = "";

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                if (request.Content is not null)
                {
                    LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
                }

                return new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body, Encoding.UTF8, _mediaType)
                };
            }
        }
    }
}
