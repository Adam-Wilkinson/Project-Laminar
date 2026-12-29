using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Storage.FileExplorer.UserActions;
using static Laminar.Domain.DataManagement.DataLocations;

namespace Laminar.Implementation.Storage.FileExplorer;

internal class FileBrowser(
    IUserActionManager actionManager, 
    IFileSystemGraph graph, 
    IFileSystemCommandService commandService,
    IFileSystem fileSystem) : IFileBrowser, IDisposable
{
    private readonly IRootFolderHandle _recyclingBinHandle = graph.CreateRootFolder(new RecyclingBinDefinition());

    public IUserActionScope ActionScope => field ??= actionManager
        .GetScope(IFileBrowser.ActionScopeKey, new StorageActionSimplifier())
        .AddContextDependency(new FileBrowserActionDependencies
        {
            FileSystem = fileSystem,
            Graph = graph,
            CommandService = commandService,
            RecyclingBin = _recyclingBinHandle.Folder
        });
    
    public Task<UserActionResult> Add(string itemName, IFileSystemFolder parent, int indexInParent, FileSystemItemType type)
        => ActionScope.ExecuteAction(new AddStorageItemAction(itemName, parent, indexInParent, type));

    public Task<UserActionResult> Move(IFileSystemItem itemToMove, IFileSystemFolder destinationFolder, int destinationIndex) 
        => ActionScope.ExecuteAction(new MoveStorageItemAction(itemToMove, destinationFolder, destinationIndex));

    public Task<UserActionResult> Delete(IFileSystemItem itemToDelete)
        => ActionScope.ExecuteAction(itemToDelete is IDeleteActionOverride actionOverride
            ? actionOverride.DeleteUserAction
            : new MoveToRecyclingBinAction(itemToDelete));

    public Task<UserActionResult> Rename(IFileSystemItem itemToRename, string newName) 
        => ActionScope.ExecuteAction(new RenameStorageItemAction(newName, itemToRename));

    public bool OpenInSystemFileBrowser(IFileSystemItem item) => fileSystem.OpenInSystemFileBrowser(item.Path);

    private class RecyclingBinDefinition : IFileSystemFolderDefinition
    {
        public FileSystemPath Path => LocalDataFolder.ChildPath("Recycling Bin");

        public IPersistentDictionary? Data => null;

        public IUserAction DeleteAction => new DeleteRecyclingBinAction();

        public InitializationFlags InitializationFlags => InitializationFlags.CreateIfMissing;
        
        public INotifications? AdditionalNotifications => null;
        
        public ModificationDecision OnRenamed(FileSystemPath newPath) => ModificationDecision.Cancel;

        public FileSystemItemStatus DefaultStatus => FileSystemItemStatus.Deleted;

        private class DeleteRecyclingBinAction : IUserAction
        {
            public Task<IUserActionExecutionOutcome> Execute(IActionContext context) =>
                Task.FromResult(IUserActionExecutionOutcome.Error(new Exception("Cannot delete the recycling bin")));
        }
    }

    public void Dispose()
    {
        _recyclingBinHandle.Dispose();
    }
}