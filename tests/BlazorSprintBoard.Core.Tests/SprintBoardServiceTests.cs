using BlazorSprintBoard.Core.Models;
using BlazorSprintBoard.Core.Services;

namespace BlazorSprintBoard.Core.Tests
{
    public sealed class SprintBoardServiceTests
    {
        private readonly SprintBoardService _sut = new();

        [Fact]
        public void MoveTask_UpdatesColumnAndTimestamp_WithoutMutatingOriginal()
        {
            var originalTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
            var movedTime = new DateTimeOffset(2026, 12, 7, 1, 15, 0, TimeSpan.Zero);

            var task = new SprintTask(
                Id: Guid.NewGuid(),
                Title: "Refactor auth middleware",
                Description: "Again",
                Column: BoardColumn.Backlog,
                Priority: TaskPriority.High,
                StoryPoints: 5,
                UpdatedAtUtc: originalTime);

            var moved = _sut.MoveTask(task, BoardColumn.InProgress, movedTime);

            Assert.Equal(BoardColumn.Backlog, task.Column);
            Assert.Equal(originalTime, task.UpdatedAtUtc);
            Assert.Equal(BoardColumn.InProgress, moved.Column);
            Assert.Equal(movedTime, moved.UpdatedAtUtc);
        }

        [Fact]
        public void CalculateMetrics_FlagsWipOverLimit_AndSumsCompletedStoryPoints()
        {
            var now = DateTimeOffset.UtcNow;
            var tasks = new[]
            {
                new SprintTask(Guid.NewGuid(), "T1", "", BoardColumn.InProgress, TaskPriority.High, 3, now),
                new SprintTask(Guid.NewGuid(), "T2", "", BoardColumn.InProgress, TaskPriority.Medium, 5, now),
                new SprintTask(Guid.NewGuid(), "T3", "", BoardColumn.InProgress, TaskPriority.Low, 2, now),
                new SprintTask(Guid.NewGuid(), "T4", "", BoardColumn.Done, TaskPriority.Critical, 8, now),
                new SprintTask(Guid.NewGuid(), "T5", "", BoardColumn.Backlog, TaskPriority.Low, 1, now)
            };

            var limits = new[]
            {
                new ColumnWipConfig(BoardColumn.Backlog, 0),
                new ColumnWipConfig(BoardColumn.InProgress, 2),
                new ColumnWipConfig(BoardColumn.Review, 2),
                new ColumnWipConfig(BoardColumn.Done, 0)
            };

            var metrics = _sut.CalculateMetrics(tasks, limits);

            Assert.Equal(5, metrics.TotalTasks);
            Assert.Equal(1, metrics.CompletedTasks);
            Assert.Equal(19, metrics.TotalStoryPoints);
            Assert.Equal(8, metrics.CompletedStoryPoints);

            var inProgress = Assert.Single(metrics.Columns, c => c.Column == BoardColumn.InProgress);
            Assert.Equal(3, inProgress.CurrentCount);
            Assert.Equal(2, inProgress.MaxWipLimit);
            Assert.Equal(10, inProgress.TotalStoryPoints);
            Assert.True(inProgress.IsOverLimit);
        }

        [Fact]
        public void MergeSnapshots_KeepsNewestTaskVersionPerId_ByUpdatedAtUtc()
        {
            var sharedId = Guid.NewGuid();
            var localOnlyId = Guid.NewGuid();
            var remoteOnlyId = Guid.NewGuid();

            var t1 = new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);
            var t2 = new DateTimeOffset(2026, 12, 7, 1, 0, 0, TimeSpan.Zero);
            var syncTime = new DateTimeOffset(2026, 12, 7, 1, 30, 0, TimeSpan.Zero);

            var local = new SprintBoardSnapshot(
                SprintName: "Sprint 42",
                Tasks:
                [
                    new SprintTask(sharedId, "Updated locally", "", BoardColumn.Review, TaskPriority.High, 3, t2),
                    new SprintTask(localOnlyId, "Local draft", "", BoardColumn.Backlog, TaskPriority.Low, 2, t1)
                ],
                WipLimits: [new ColumnWipConfig(BoardColumn.InProgress, 3)],
                LastSyncedAtUtc: t1);

            var remote = new SprintBoardSnapshot(
                SprintName: "Sprint 42",
                Tasks:
                [
                    new SprintTask(sharedId, "Stale remote", "", BoardColumn.InProgress, TaskPriority.High, 3, t1),
                    new SprintTask(remoteOnlyId, "Teammate ticket", "", BoardColumn.Backlog, TaskPriority.Medium, 5, t2)
                ],
                WipLimits: [new ColumnWipConfig(BoardColumn.InProgress, 3)],
                LastSyncedAtUtc: t2);

            var merged = _sut.MergeSnapshots(local, remote, syncTime);

            Assert.Equal(3, merged.Tasks.Count);
            Assert.Equal(syncTime, merged.LastSyncedAtUtc);

            var mergedShared = Assert.Single(merged.Tasks, t => t.Id == sharedId);
            Assert.Equal("Updated locally", mergedShared.Title);
            Assert.Equal(BoardColumn.Review, mergedShared.Column);

            Assert.Contains(merged.Tasks, t => t.Id == localOnlyId);
            Assert.Contains(merged.Tasks, t => t.Id == remoteOnlyId);
        }
    }
}