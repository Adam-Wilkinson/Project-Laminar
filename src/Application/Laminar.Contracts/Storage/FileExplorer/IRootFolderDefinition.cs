using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Storage.FileExplorer;

/// <summary>
/// The definition used to create an <see cref="IFileSystemFolder"/>
/// </summary>
public interface IFileSystemFolderDefinition
{
    /// <summary>
    /// The path at which to create the folder
    /// </summary>
    public FileSystemPath Path { get; }

    /// <summary>
    /// The serialized runtime data about the folder
    /// </summary>
    public IPersistentDictionary? Data { get; }

    /// <summary>
    /// Gets the delete action of the folder
    /// </summary>
    public IUserAction DeleteAction { get; }
    
    /// <summary>
    /// The default status of the folder and its children
    /// </summary>
    public FileSystemItemStatus DefaultStatus { get; }

    /// <summary>
    /// Flags that are queried during the initialization process
    /// </summary>
    public InitializationFlags InitializationFlags { get; }
    
    /// <summary>
    /// A set of notifications to be added to the folder's notifications
    /// </summary>
    public INotifications? AdditionalNotifications { get; }

    /// <summary>
    /// A function called before the folder is renamed
    /// </summary>
    /// <returns>Information on whether to proceed with the renaming</returns>
    public ModificationDecision OnRenamed(FileSystemPath newPath);
}

public enum ModificationDecision {  Proceed, Cancel, Handled }

public enum InitializationFlags { None = 0, CreateIfMissing = 1 }