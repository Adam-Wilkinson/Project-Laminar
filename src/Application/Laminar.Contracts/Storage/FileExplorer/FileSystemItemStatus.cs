namespace Laminar.Contracts.Storage.FileExplorer;

[Flags]
public enum FileSystemItemStatus
{
    /// <summary>
    /// The item exists and is active
    /// </summary>
    Ok = 0,
    
    /// <summary>
    /// The item's resources have been disposed, and it should be considered deleted
    /// </summary>
    Deleted = 1,
    
    /// <summary>
    /// The item cannot be found within the file system
    /// </summary>
    ItemMissing = 2,
}