using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.Actions;

namespace Laminar.Implementation.Workspaces;

public class WorkspaceRootFolderDefinition(
    FileSystemPath path, 
    IPersistentDictionary data,
    INotifications additionalNotifications,
    Func<FileSystemPath, ModificationDecision> onRenamed) 
    : IFileSystemFolderDefinition
{
    public FileSystemPath Path { get; } = path;

    public IPersistentDictionary? Data { get; } = data;

    public IUserAction DeleteAction { get; } = new RemoveWorkspaceAction(path);

    public InitializationFlags InitializationFlags => InitializationFlags.None;
    
    public INotifications? AdditionalNotifications => additionalNotifications;
    
    public ModificationDecision OnRenamed(FileSystemPath newPath) => onRenamed(newPath);

    public FileSystemItemStatus DefaultStatus => FileSystemItemStatus.Ok;
}