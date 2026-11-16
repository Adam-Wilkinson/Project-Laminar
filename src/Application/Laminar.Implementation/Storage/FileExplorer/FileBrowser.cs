using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.IO;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Storage.FileExplorer.UserActions;
using static Laminar.Domain.DataManagement.DataLocations;

namespace Laminar.Implementation.Storage.FileExplorer;

internal class FileBrowser(
    IUserActionManager actionManager, 
    IFileSystemGraph graph, 
    IFileSystemCommandService commandService, 
    IFileSystem fileSystem) : IFileBrowser
{
    private static readonly FileSystemPath RecyclingBinLocation = LocalDataFolder.ChildPath("Recycling Bin");
    
    private readonly FileBrowserActionDependencies _actionDependencies = new()
    {
        FileSystem = fileSystem,
        Graph = graph,
        CommandService = commandService,
        RecyclingBin = graph.CreateRootFolder(RecyclingBinLocation)
    };

    public IUserActionScope ActionScope => field ??=
        actionManager.GetScope(IFileBrowser.ActionScopeKey, new StorageActionSimplifier(_actionDependencies));
    
    public Task<UserActionResult> Add(string itemName, IFileSystemFolder parent, int indexInParent, FileSystemItemType type)
        => ActionScope.ExecuteAction(new AddStorageItemAction(itemName, parent, indexInParent, type, _actionDependencies));

    public Task<UserActionResult> Move(IFileSystemItem itemToMove, IFileSystemFolder destinationFolder, int destinationIndex) 
        => ActionScope.ExecuteAction(new MoveStorageItemAction(itemToMove, destinationFolder, destinationIndex, _actionDependencies));

    public Task<UserActionResult> Delete(IFileSystemItem itemToDelete) 
        => ActionScope.ExecuteAction(new DeleteStorageItemAction(itemToDelete, _actionDependencies));

    public Task<UserActionResult> Rename(IFileSystemItem itemToRename, string newName) 
        => ActionScope.ExecuteAction(new RenameStorageItemAction(newName, itemToRename, _actionDependencies));

    public bool OpenInSystemFileBrowser(IFileSystemItem item) => fileSystem.OpenInSystemFileBrowser(item.Path);
}