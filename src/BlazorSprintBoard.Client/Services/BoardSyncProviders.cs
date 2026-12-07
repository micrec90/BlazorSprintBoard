using BlazorSprintBoard.Core.Models;
using BlazorSprintBoard.Core.Services;
using Microsoft.JSInterop;
using System.Net.Http.Json;
using System.Text.Json;

namespace BlazorSprintBoard.Client.Services
{
    public sealed class LocalStorageBoardProvider(IJSRuntime jsRuntime) : IBoardSyncProvider
    {
        private const string StorageKey = "BlazorSprintBoard.Snapshot.v1";

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        public string ProviderName => "Local Storage";

        public async Task<SprintBoardSnapshot?> LoadAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var json = await jsRuntime.InvokeAsync<string?>("sprintBoardInterop.getItem", cancellationToken, StorageKey);

                if (string.IsNullOrWhiteSpace(json))
                    return null;

                return JsonSerializer.Deserialize<SprintBoardSnapshot>(json, SerializerOptions);
            }
            catch (Exception ex) when (ex is JSException or JsonException)
            {
                return null;
            }
        }

        public async Task<SyncResult> PushAsync(
            SprintBoardSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var json = JsonSerializer.Serialize(snapshot, SerializerOptions);
                var saved = await jsRuntime.InvokeAsync<bool>("sprintBoardInterop.setItem", cancellationToken, StorageKey, json);

                return saved ? new SyncResult(true, ProviderName, "Saved snapshot to browser localStorage.") : new SyncResult(false, ProviderName, "Browser blocked writing to localStorage.");
            }
            catch (JSException ex)
            {
                return new SyncResult(false, ProviderName, $"localStorage error: {ex.Message}");
            }
        }

        public async Task<SyncResult> PullAndMergeAsync(
            SprintBoardSnapshot localSnapshot,
            CancellationToken cancellationToken = default)
        {
            var loaded = await LoadAsync(cancellationToken);
            return new SyncResult(true, ProviderName, loaded is null ? "No existing local snapshot found." : "Loaded snapshot from localStorage.", loaded);
        }
    }

    public sealed class SimulatedApiBoardProvider(SprintBoardService boardService) : IBoardSyncProvider
    {
        private SprintBoardSnapshot? _remoteStore;

        public string ProviderName => "Simulated API";

        public bool SimulateFailure { get; set; }

        public int SimulatedDelayMs { get; set; } = 250;

        public Task<SprintBoardSnapshot?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(_remoteStore);

        public async Task<SyncResult> PushAsync(SprintBoardSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (SimulatedDelayMs > 0)
                await Task.Delay(SimulatedDelayMs, cancellationToken);

            if (SimulateFailure)
            {
                return new SyncResult(false, ProviderName, "Simulated 503 Service Unavailable - remote API refused the push.");
            }

            _remoteStore = snapshot with { LastSyncedAtUtc = DateTimeOffset.UtcNow };
            return new SyncResult(true, ProviderName, $"Synced {snapshot.Tasks.Count} tasks to simulated remote API.", _remoteStore);
        }

        public async Task<SyncResult> PullAndMergeAsync(SprintBoardSnapshot localSnapshot, CancellationToken cancellationToken = default)
        {
            if (SimulatedDelayMs > 0)
                await Task.Delay(SimulatedDelayMs, cancellationToken);

            if (SimulateFailure)
            {
                return new SyncResult(false, ProviderName, "Simulated network timeout while pulling remote sprint state.");
            }

            var now = DateTimeOffset.UtcNow;
            var merged = _remoteStore is null ? localSnapshot with { LastSyncedAtUtc = now } : boardService.MergeSnapshots(localSnapshot, _remoteStore, now);

            _remoteStore = merged;
            return new SyncResult(true, ProviderName, "Pulled and merged remote sprint changes.", merged);
        }
    }

    public sealed class HttpApiBoardProvider(HttpClient httpClient, SprintBoardService boardService) : IBoardSyncProvider
    {
        public string ProviderName => "REST API (HttpClient)";

        public async Task<SprintBoardSnapshot?> LoadAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                return await httpClient.GetFromJsonAsync<SprintBoardSnapshot>("api/board", cancellationToken);
            }
            catch (HttpRequestException)
            {
                return null;
            }
        }

        public async Task<SyncResult> PushAsync(SprintBoardSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await httpClient.PutAsJsonAsync("api/board", snapshot, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return new SyncResult(false, ProviderName, $"API push failed with status {(int)response.StatusCode} ({response.ReasonPhrase}).");
                }

                return new SyncResult(true, ProviderName, "Pushed sprint snapshot to REST API.");
            }
            catch (HttpRequestException ex)
            {
                return new SyncResult(false, ProviderName, $"Network error during push: {ex.Message}");
            }
        }

        public async Task<SyncResult> PullAndMergeAsync(SprintBoardSnapshot localSnapshot, CancellationToken cancellationToken = default)
        {
            try
            {
                var remote = await httpClient.GetFromJsonAsync<SprintBoardSnapshot>("api/board", cancellationToken);
                if (remote is null)
                    return new SyncResult(false, ProviderName, "Remote API returned an empty snapshot.");

                var merged = boardService.MergeSnapshots(localSnapshot, remote, DateTimeOffset.UtcNow);
                return new SyncResult(true, ProviderName, "Merged remote API state into local board.", merged);
            }
            catch (HttpRequestException ex)
            {
                return new SyncResult(false, ProviderName, $"Network error during pull: {ex.Message}");
            }
        }
    }
}
