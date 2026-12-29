using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;

namespace Laminar.Avalonia.ViewModels.Design;

public class DesignFileBrowser : IFileBrowser
{
    public IUserActionScope ActionScope => throw new InvalidOperationException();

    public Task<UserActionResult> Add(string itemName, IFileSystemFolder parentFolder, int indexInParent, FileSystemItemType type)
        => Task.FromResult(UserActionResult.Success());

    public Task<UserActionResult> Move(IFileSystemItem itemToMove, IFileSystemFolder destinationFolder, int destinationIndex) 
        => Task.FromResult(UserActionResult.Success());

    public Task<UserActionResult> Delete(IFileSystemItem itemToDelete) 
        => Task.FromResult(UserActionResult.Success());

    public Task<UserActionResult> Rename(IFileSystemItem itemToRename, string newName) 
        => Task.FromResult(UserActionResult.Success());

    public bool OpenInSystemFileBrowser(IFileSystemItem item) => false;
}