namespace uSync.Engage.Handlers;

/// <summary>
///  an Engage handler that exports when Engage tells us something has changed.
/// </summary>
public interface IEngageSyncHandler
{
    Task TakeSnapshotAsync();

    /// <summary>
    ///  export everything of this type again, and mark anything that's gone as deleted.
    /// </summary>
    /// <returns>the items that were exported or marked as deleted (none when export on save is off).</returns>
    Task<IReadOnlyCollection<object>> EngageItemsChangedAsync();
}
