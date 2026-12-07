using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SudokuBreaker.Web.Api
{
    /// <summary>
    /// Typed client for the SudokuBreaker API.
    /// Network failures surface as <see cref="HttpRequestException"/>.
    /// </summary>
    public sealed class PuzzleApiClient : IPuzzleClient
    {
        internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly HttpClient _http;

        public PuzzleApiClient(HttpClient http)
        {
            _http = http;
        }

        public Uri? BaseAddress => _http.BaseAddress;

        public async Task<SolveOutcome> SolveAsync(SolvePuzzleRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var response = await _http.PostAsJsonAsync("api/puzzles/solve", request, JsonOptions, cancellationToken);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.UnprocessableEntity)
            {
                var puzzle = await response.Content.ReadFromJsonAsync<PuzzleResponse>(JsonOptions, cancellationToken)
                    ?? throw new HttpRequestException("The API returned an empty puzzle.");
                return SolveOutcome.Success(puzzle);
            }

            return SolveOutcome.Failure(await ReadProblemAsync(response, cancellationToken));
        }

        public async Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var response = await _http.GetAsync($"api/puzzles/{id}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PuzzleResponse>(JsonOptions, cancellationToken);
        }

        /// <summary>
        /// Solver steps for replaying the search of puzzle <paramref name="id"/>, or null when the puzzle does not exist.
        /// </summary>
        public async Task<TraceOutcome?> GetTraceAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var response = await _http.GetAsync($"api/puzzles/{id}/trace", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.IsSuccessStatusCode)
            {
                var trace = await response.Content.ReadFromJsonAsync<SolverTraceResponse>(JsonOptions, cancellationToken)
                    ?? throw new HttpRequestException("The API returned an empty trace.");
                return TraceOutcome.Success(trace);
            }

            return TraceOutcome.Failure(await ReadProblemAsync(response, cancellationToken));
        }

        public async Task<IReadOnlyList<PuzzleResponse>> GetHistoryAsync(int count = 20, CancellationToken cancellationToken = default)
        {
            var history = await _http.GetFromJsonAsync<List<PuzzleResponse>>(
                $"api/puzzles/history?count={count}", JsonOptions, cancellationToken);
            return history ?? new List<PuzzleResponse>();
        }

        public async Task<SolverAlgorithms> GetAlgorithmsAsync(CancellationToken cancellationToken = default)
        {
            return await _http.GetFromJsonAsync<SolverAlgorithms>("api/puzzles/algorithms", JsonOptions, cancellationToken)
                ?? throw new HttpRequestException("The API returned no solver algorithms.");
        }

        public async Task<AnalyzeOutcome> AnalyzeAsync(
            Stream image,
            string fileName,
            string contentType,
            PixelRectangle? crop = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(image);

            using var content = new MultipartFormDataContent();
            var file = new StreamContent(image);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Add(file, "image", fileName);
            if (crop is not null)
            {
                content.Add(new StringContent(crop.X.ToString(CultureInfo.InvariantCulture)), "cropX");
                content.Add(new StringContent(crop.Y.ToString(CultureInfo.InvariantCulture)), "cropY");
                content.Add(new StringContent(crop.Width.ToString(CultureInfo.InvariantCulture)), "cropWidth");
                content.Add(new StringContent(crop.Height.ToString(CultureInfo.InvariantCulture)), "cropHeight");
            }

            using var response = await _http.PostAsync("api/puzzles/analyze", content, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var analysis = await response.Content.ReadFromJsonAsync<ScreenshotAnalysis>(JsonOptions, cancellationToken)
                    ?? throw new HttpRequestException("The API returned an empty analysis.");
                return AnalyzeOutcome.Success(analysis);
            }

            return AnalyzeOutcome.Failure(await ReadProblemAsync(response, cancellationToken));
        }

        private static async Task<ApiProblem> ReadProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            ApiProblem? problem = null;
            try
            {
                problem = await response.Content.ReadFromJsonAsync<ApiProblem>(JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
            }
            catch (NotSupportedException)
            {
            }

            return problem ?? new ApiProblem
            {
                Status = (int)response.StatusCode,
                Title = $"The API returned {(int)response.StatusCode} {response.ReasonPhrase}."
            };
        }
    }
}
