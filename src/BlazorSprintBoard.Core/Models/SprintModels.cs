namespace BlazorSprintBoard.Core.Models
{
    public enum BoardColumn
    {
        Backlog = 0,
        InProgress = 1,
        Review = 2,
        Done = 3
    }

    public enum TaskPriority
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Critical = 3
    }

    public sealed record SprintTask(
        Guid Id,
        string Title,
        string Description,
        BoardColumn Column,
        TaskPriority Priority,
        int StoryPoints,
        DateTimeOffset UpdatedAtUtc
    );

    public sealed record ColumnWipConfig(
        BoardColumn Column,
        int MaxWipLimit
    );

    public sealed record SprintBoardSnapshot(
        string SprintName,
        IReadOnlyList<SprintTask> Tasks,
        IReadOnlyList<ColumnWipConfig> WipLimits,
        DateTimeOffset LastSyncedAtUtc
    );
}
