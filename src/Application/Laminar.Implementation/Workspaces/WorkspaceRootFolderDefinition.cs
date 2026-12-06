using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.Actions;

namespace Laminar.Implementation.Workspaces;

public class WorkspaceRootFolderDefinition : IFileSystemFolderDefinition
{
    public FileSystemPath Path { get; }
    
    public IPersistentDictionary? Data { get; }
    
    public IUserAction DeleteAction { get; } = new RemoveWorkspaceAction()

    public ModificationDecision OnRenamed(FileSystemPath newPath)
    {
        
    }

    public FileSystemItemStatus DefaultStatus => FileSystemItemStatus.Ok;
    
    public void Dispose()
    {
        throw new NotImplementedException();
    }
}