using BlazorSprintBoard.Core.Models;

namespace BlazorSprintBoard.Core.Services
{
    public sealed record ColumnWipStatus(
        BoardColumn Column,
        int CurrentCount,
        int MaxWipLimit,
        int TotalStoryPoints,
        bool IsOverLimit);

    public sealed record SprintMetricsSummary(
        int TotalTasks,
        int CompletedTasks,
        int TotalStoryPoints,
        int CompletedStoryPoints,
        IReadOnlyList<ColumnWipStatus> Columns);

    public sealed class SprintBoardService
    {
        private static readonly BoardColumn[] OrderedColumns =
        [
            BoardColumn.Backlog,
            BoardColumn.InProgress,
            BoardColumn.Review,
            BoardColumn.Done
        ];

        public SprintTask MoveTask(SprintTask task, BoardColumn targetColumn, DateTimeOffset nowUtc)
        {
            ArgumentNullException.ThrowIfNull(task);

            return task with
            {
                Column = targetColumn,
                UpdatedAtUtc = nowUtc
            };
        }

        public SprintMetricsSummary CalculateMetrics(IEnumerable<SprintTask> tasks, IEnumerable<ColumnWipConfig> wipLimits)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            ArgumentNullException.ThrowIfNull(wipLimits);

            var taskList = tasks.ToList();
            var limitMap = wipLimits.ToDictionary(w => w.Column, w => Math.Max(0, w.MaxWipLimit));

            var columnStatuses = OrderedColumns.Select(col =>
            {
                var colTasks = taskList.Where(t => t.Column == col).ToList();
                var limit = limitMap.GetValueOrDefault(col, 0);
                var count = colTasks.Count;
                var points = colTasks.Sum(t => t.StoryPoints);
                var isOver = limit > 0 && count > limit;

                return new ColumnWipStatus(
                    Column: col,
                    CurrentCount: count,
                    MaxWipLimit: limit,
                    TotalStoryPoints: points,
                    IsOverLimit: isOver);
            }).ToList();

            var totalPoints = taskList.Sum(t => t.StoryPoints);
            var completedPoints = taskList.Where(t => t.Column == BoardColumn.Done).Sum(t => t.StoryPoints);

            var completedCount = taskList.Count(t => t.Column == BoardColumn.Done);

            return new SprintMetricsSummary(
                TotalTasks: taskList.Count,
                CompletedTasks: completedCount,
                TotalStoryPoints: totalPoints,
                CompletedStoryPoints: completedPoints,
                Columns: columnStatuses
            );
        }

        public SprintBoardSnapshot MergeSnapshots(SprintBoardSnapshot local, SprintBoardSnapshot remote, DateTimeOffset syncedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(local);
            ArgumentNullException.ThrowIfNull(remote);

            var mergedById = new Dictionary<Guid, SprintTask>();

            foreach (var task in remote.Tasks)
            {
                mergedById[task.Id] = task;
            }

            foreach (var localTask in local.Tasks)
            {
                if (!mergedById.TryGetValue(localTask.Id, out var remoteTask) || localTask.UpdatedAtUtc >= remoteTask.UpdatedAtUtc)
                    mergedById[localTask.Id] = localTask;
            }

            var wipLimits = local.WipLimits.Count > 0 ? local.WipLimits : remote.WipLimits;
            var sprintName = string.IsNullOrWhiteSpace(local.SprintName) ? remote.SprintName : local.SprintName;

            return new SprintBoardSnapshot(
                SprintName: sprintName,
                Tasks: mergedById.Values.OrderBy(t => t.Column).ThenByDescending(t => t.UpdatedAtUtc).ToList(),
                WipLimits: wipLimits,
                LastSyncedAtUtc: syncedAtUtc
            );
        }
    }
}