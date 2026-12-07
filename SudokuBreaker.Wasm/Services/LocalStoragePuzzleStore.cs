using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Wasm.Services
{
    /// <summary>
    /// Stores solved puzzles in browser <c>localStorage</c> with a bounded history cap.
    /// </summary>
    public sealed class LocalStoragePuzzleStore : IPuzzleStore
    {
        private const string StorageKey = "sudokubreaker:puzzles:v1";
        private const int MaxStoredPuzzles = 100;

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly IJSRuntime _js;
        private List<PuzzleResponse>? _cache;

        public LocalStoragePuzzleStore(IJSRuntime js)
        {
            ArgumentNullException.ThrowIfNull(js);
            _js = js;
        }

        public async Task<IReadOnlyList<PuzzleResponse>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var items = await LoadAsync(cancellationToken);
            return items.ToArray();
        }

        public async Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var items = await LoadAsync(cancellationToken);
            return items.FirstOrDefault(p => p.Id == id);
        }

        public async Task<PuzzleResponse?> GetByFingerprintAsync(string fingerprint, CancellationToken cancellationToken = default)
        {
            var items = await LoadAsync(cancellationToken);
            return items.FirstOrDefault(p => string.Equals(p.Fingerprint, fingerprint, StringComparison.Ordinal));
        }

        public async Task SaveAsync(PuzzleResponse puzzle, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(puzzle);

            var items = await LoadAsync(cancellationToken);
            items.RemoveAll(p => p.Id == puzzle.Id || string.Equals(p.Fingerprint, puzzle.Fingerprint, StringComparison.Ordinal));
            items.Insert(0, puzzle);
            if (items.Count > MaxStoredPuzzles)
            {
                items.RemoveRange(MaxStoredPuzzles, items.Count - MaxStoredPuzzles);
            }

            try
            {
                var json = JsonSerializer.Serialize(items, JsonOptions);
                await _js.InvokeVoidAsync("localStorage.setItem", cancellationToken, StorageKey, json);
            }
            catch (JSException)
            {
                // Keep in-memory cache working even if browser storage is restricted or full.
            }
        }

        private async Task<List<PuzzleResponse>> LoadAsync(CancellationToken cancellationToken)
        {
            if (_cache is not null)
            {
                return _cache;
            }

            try
            {
                var json = await _js.InvokeAsync<string?>("localStorage.getItem", cancellationToken, StorageKey);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    _cache = JsonSerializer.Deserialize<List<PuzzleResponse>>(json, JsonOptions) ?? new List<PuzzleResponse>();
                    return _cache;
                }
            }
            catch (JSException)
            {
            }
            catch (JsonException)
            {
            }

            _cache = new List<PuzzleResponse>();
            return _cache;
        }
    }
}
