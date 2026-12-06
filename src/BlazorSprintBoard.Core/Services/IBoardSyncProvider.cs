using BlazorSprintBoard.Core.Models;
namespace BlazorSprintBoard.Core.Services
{
    public sealed record SyncResult(
        bool Succeeded,
        string ProviderName,
        string Message,
        SprintBoardSnapshot? RemoteSnapshot = null);

    public interface IBoardSyncProvider
    {
        string ProviderName { get; }

        Task<SprintBoardSnapshot?> LoadAsync(CancellationToken cancellationToken = default);

        Task<SyncResult> PushAsync(SprintBoardSnapshot snapshot, CancellationToken cancellationToken = default);

        Task<SyncResult> PullAndMergeAsync(SprintBoardSnapshot localSnapshot, CancellationToken cancellationToken = default);
    }
}
