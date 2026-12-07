using BlazorSprintBoard.Core.Models;
using BlazorSprintBoard.Core.Services;

namespace BlazorSprintBoard.Client.Services
{
    public enum SyncMode
    {
        LocalOnly = 0,
        SimulatedApi = 1,
        RestApi = 2
    }

    public sealed class BoardStateService(SprintBoardService boardService, LocalStorageBoardProvider localProvider, SimulatedApiBoardProvider simulatedApiProvider, HttpApiBoardProvider httpApiProvider)
    {
        private readonly List<SprintTask> _tasks = [];
        private readonly Dictionary<BoardColumn, int> _wipLimits = new()
        {
            [BoardColumn.Backlog] = 0, // 0 = no cap
            [BoardColumn.InProgress] = 3,
            [BoardColumn.Review] = 2,
            [BoardColumn.Done] = 0
        };

        public event Action? OnChange;

        public bool IsInitialized { get; private set; }
        public bool IsSyncing { get; private set; }
        public string SprintName { get; private set; } = "Sprint 42 — Ship or Complain";
        public SyncMode ActiveSyncMode { get; private set; } = SyncMode.LocalOnly;
        public SyncResult? LastSyncResult { get; private set; }
        public DateTimeOffset? LastSyncedAtUtc { get; private set; }

        public IReadOnlyList<SprintTask> Tasks => _tasks;
        public IReadOnlyList<ColumnWipConfig> WipLimits => _wipLimits.Select(kvp => new ColumnWipConfig(kvp.Key, kvp.Value)).ToList();

        public bool SimulateApiFailure
        {
            get => simulatedApiProvider.SimulateFailure;
            set
            {
                simulatedApiProvider.SimulateFailure = value;
                NotifyChanged();
            }
        }

        public async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (IsInitialized)
                return;

            var saved = await localProvider.LoadAsync(cancellationToken);
            if (saved is not null && saved.Tasks.Count > 0)
                LoadFromSnapshot(saved);
            else
            {
                SeedDefaultBoard();
                await localProvider.PushAsync(CreateSnapshot(), cancellationToken);
            }

            IsInitialized = true;
            NotifyChanged();
        }

        public SprintMetricsSummary GetMetrics() => boardService.CalculateMetrics(_tasks, WipLimits);

        public async Task AddTaskAsync(string title, string description, TaskPriority priority, int storyPoints, BoardColumn column = BoardColumn.Backlog, CancellationToken cancellationToken = default)
        {
            var now = DateTimeOffset.UtcNow;
            var task = new SprintTask(
                Id: Guid.NewGuid(),
                Title: title.Trim(),
                Description: description.Trim(),
                Column: column,
                Priority: priority,
                StoryPoints: Math.Clamp(storyPoints, 1, 21),
                UpdatedAtUtc: now);

            _tasks.Insert(0, task);
            await PersistLocallyAndMaybeSyncAsync(cancellationToken);
        }

        public async Task MoveTaskAsync(Guid taskId, BoardColumn targetColumn, CancellationToken cancellationToken = default)
        {
            var index = _tasks.FindIndex(t => t.Id == taskId);
            if (index < 0)
                return;

            var current = _tasks[index];
            if (current.Column == targetColumn)
                return;

            _tasks[index] = boardService.MoveTask(current, targetColumn, DateTimeOffset.UtcNow);
            await PersistLocallyAndMaybeSyncAsync(cancellationToken);
        }

        public async Task DeleteTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
        {
            var removed = _tasks.RemoveAll(t => t.Id == taskId);
            if (removed > 0)
                await PersistLocallyAndMaybeSyncAsync(cancellationToken);
        }

        public async Task UpdateWipLimitAsync(BoardColumn column, int maxWipLimit, CancellationToken cancellationToken = default)
        {
            _wipLimits[column] = Math.Clamp(maxWipLimit, 0, 25);
            await PersistLocallyAndMaybeSyncAsync(cancellationToken);
        }

        public async Task SetSyncModeAsync(SyncMode mode, CancellationToken cancellationToken = default)
        {
            ActiveSyncMode = mode;
            if (mode != SyncMode.LocalOnly)
                await SyncNowAsync(cancellationToken);
            else
            {
                LastSyncResult = new SyncResult(true, "Local Storage", "Switched to local-only mode.");
                NotifyChanged();
            }
        }

        public async Task SyncNowAsync(CancellationToken cancellationToken = default)
        {
            IsSyncing = true;
            NotifyChanged();

            try
            {
                var localSnapshot = CreateSnapshot();
                var provider = GetRemoteProvider();

                if (provider is null)
                {
                    LastSyncResult = await localProvider.PushAsync(localSnapshot, cancellationToken);
                    LastSyncedAtUtc = DateTimeOffset.UtcNow;
                    return;
                }

                var mergeResult = await provider.PullAndMergeAsync(localSnapshot, cancellationToken);
                if (!mergeResult.Succeeded)
                {
                    LastSyncResult = mergeResult;
                    return;
                }

                if (mergeResult.RemoteSnapshot is not null)
                    LoadFromSnapshot(mergeResult.RemoteSnapshot);

                var pushResult = await provider.PushAsync(CreateSnapshot(), cancellationToken);
                await localProvider.PushAsync(CreateSnapshot(), cancellationToken);

                LastSyncedAtUtc = DateTimeOffset.UtcNow;
                LastSyncResult = pushResult.Succeeded ? new SyncResult(true, provider.ProviderName, $"{mergeResult.Message} {pushResult.Message}".Trim()) : pushResult;
            }
            finally
            {
                IsSyncing = false;
                NotifyChanged();
            }
        }

        private async Task PersistLocallyAndMaybeSyncAsync(CancellationToken cancellationToken)
        {
            await localProvider.PushAsync(CreateSnapshot(), cancellationToken);
            NotifyChanged();

            if (ActiveSyncMode != SyncMode.LocalOnly)
                await SyncNowAsync(cancellationToken);
        }

        private IBoardSyncProvider? GetRemoteProvider() => ActiveSyncMode switch
        {
            SyncMode.SimulatedApi => simulatedApiProvider,
            SyncMode.RestApi => httpApiProvider,
            _ => null
        };

        private SprintBoardSnapshot CreateSnapshot() => new(
            SprintName: SprintName,
            Tasks: [.. _tasks],
            WipLimits: WipLimits,
            LastSyncedAtUtc: LastSyncedAtUtc ?? DateTimeOffset.UtcNow
        );

        private void LoadFromSnapshot(SprintBoardSnapshot snapshot)
        {
            if (!string.IsNullOrWhiteSpace(snapshot.SprintName))
                SprintName = snapshot.SprintName;

            _tasks.Clear();
            _tasks.AddRange(snapshot.Tasks);

            foreach (var limit in snapshot.WipLimits)
            {
                _wipLimits[limit.Column] = Math.Clamp(limit.MaxWipLimit, 0, 25);
            }

            LastSyncedAtUtc = snapshot.LastSyncedAtUtc;
        }

        private void SeedDefaultBoard()
        {
            var now = DateTimeOffset.UtcNow;
            _tasks.Clear();
            _tasks.AddRange([
                new SprintTask(
                Guid.NewGuid(),
                "Fix drag-and-drop column edge case",
                "Stop cards from disappearing into the void when dropped on column padding.",
                BoardColumn.InProgress,
                TaskPriority.High,
                5,
                now.AddMinutes(-35)),
            new SprintTask(
                Guid.NewGuid(),
                "Pretend to review PR #104",
                "Check naming conventions and ask why we didn't extract an interface.",
                BoardColumn.Review,
                TaskPriority.Medium,
                3,
                now.AddHours(-2)),
            new SprintTask(
                Guid.NewGuid(),
                "Add simulated API outage toggle",
                "Let QA test sync failure banners without unplugging the router.",
                BoardColumn.Backlog,
                TaskPriority.Medium,
                3,
                now.AddHours(-5)),
            new SprintTask(
                Guid.NewGuid(),
                "Wire up localStorage persistence",
                "Keep tasks alive across page reloads so nobody loses their excuses.",
                BoardColumn.Done,
                TaskPriority.High,
                5,
                now.AddDays(-1))
            ]);
        }

        private void NotifyChanged() => OnChange?.Invoke();
    }
}
