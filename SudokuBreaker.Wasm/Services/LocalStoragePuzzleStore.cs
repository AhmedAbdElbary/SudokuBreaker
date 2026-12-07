using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using SudokuBreaker.Web.Api;

namespace SudokuBreaker.Wasm.Services
{
    /// <summary>
    /// Stores solved puzzles in browser <c>localStorage</c> with a bounded history cap
    /// and cross-tab read-merge-write synchronization via the Web Locks API.
    /// </summary>
    public sealed class LocalStoragePuzzleStore : IPuzzleStore, IAsyncDisposable
    {
        private const string StorageKey = "sudokubreaker:puzzles:v1";
        private const string LockName = "sudokubreaker:puzzles:lock";
        private const int MaxStoredPuzzles = 100;

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly IJSRuntime _js;
        private readonly List<PuzzleResponse> _fallback = new();
        private IJSObjectReference? _module;

        public LocalStoragePuzzleStore(IJSRuntime js)
        {
            ArgumentNullException.ThrowIfNull(js);
            _js = js;
        }

        public async Task<IReadOnlyList<PuzzleResponse>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var items = await LoadFreshAsync(cancellationToken);
            return items.ToArray();
        }

        public async Task<PuzzleResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var items = await LoadFreshAsync(cancellationToken);
            return items.FirstOrDefault(p => p.Id == id);
        }

        public async Task<PuzzleResponse?> GetByFingerprintAsync(string fingerprint, CancellationToken cancellationToken = default)
        {
            var items = await LoadFreshAsync(cancellationToken);
            return items.FirstOrDefault(p => string.Equals(p.Fingerprint, fingerprint, StringComparison.Ordinal));
        }

        public async Task SaveAsync(PuzzleResponse puzzle, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(puzzle);

            try
            {
                var module = await GetModuleAsync(cancellationToken);
                var json = JsonSerializer.Serialize(puzzle, JsonOptions);
                await module.InvokeVoidAsync("save", cancellationToken, StorageKey, LockName, json, MaxStoredPuzzles);
                _fallback.RemoveAll(p => p.Id == puzzle.Id || string.Equals(p.Fingerprint, puzzle.Fingerprint, StringComparison.Ordinal));
            }
            catch (JSException)
            {
                // Keep in-memory fallback working even if browser storage is restricted or full.
                _fallback.RemoveAll(p => p.Id == puzzle.Id || string.Equals(p.Fingerprint, puzzle.Fingerprint, StringComparison.Ordinal));
                _fallback.Insert(0, puzzle);
                if (_fallback.Count > MaxStoredPuzzles)
                {
                    _fallback.RemoveRange(MaxStoredPuzzles, _fallback.Count - MaxStoredPuzzles);
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_module is not null)
            {
                try
                {
                    await _module.DisposeAsync();
                }
                catch (JSDisconnectedException)
                {
                }
            }
        }

        private async Task<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken)
        {
            return _module ??= await _js.InvokeAsync<IJSObjectReference>("import", cancellationToken, "./js/puzzleStore.js");
        }

        private async Task<List<PuzzleResponse>> LoadFreshAsync(CancellationToken cancellationToken)
        {
            try
            {
                var module = await GetModuleAsync(cancellationToken);
                var json = await module.InvokeAsync<string?>("readAll", cancellationToken, StorageKey);
                var stored = !string.IsNullOrWhiteSpace(json)
                    ? JsonSerializer.Deserialize<List<PuzzleResponse>>(json, JsonOptions) ?? new List<PuzzleResponse>()
                    : new List<PuzzleResponse>();

                return MergeWithFallback(stored);
            }
            catch (JSException)
            {
                return _fallback;
            }
            catch (JsonException)
            {
                return _fallback;
            }
        }

        private List<PuzzleResponse> MergeWithFallback(List<PuzzleResponse> stored)
        {
            if (_fallback.Count == 0)
            {
                return stored;
            }

            var merged = new List<PuzzleResponse>(Math.Min(MaxStoredPuzzles, _fallback.Count + stored.Count));
            var seenIds = new HashSet<Guid>();
            var seenFingerprints = new HashSet<string>(StringComparer.Ordinal);

            foreach (var puzzle in _fallback.Concat(stored).OrderByDescending(p => p.CreatedAt))
            {
                if (merged.Count >= MaxStoredPuzzles)
                {
                    break;
                }

                if (seenIds.Add(puzzle.Id) && seenFingerprints.Add(puzzle.Fingerprint))
                {
                    merged.Add(puzzle);
                }
            }

            return merged;
        }
    }
}
