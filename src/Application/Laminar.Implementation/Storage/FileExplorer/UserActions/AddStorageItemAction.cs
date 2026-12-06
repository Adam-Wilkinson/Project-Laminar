using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Domain.Exceptions;

namespace Laminar.Implementation.Storage.FileExplorer.UserActions;

internal readonly struct AddStorageItemAction(
    string newItemName, 
    IFileSystemFolder parent, 
    int indexInParent,
    FileSystemItemType itemType) 
    : IUserAction
{
    public string ItemNameAndExtension { get; } = newItemName + itemType.Extension;

    public IFileSystemFolder Parent { get; } = parent;
    
    public int IndexInParent => indexInParent;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this)));
        }
        
        IFileSystemItem newItem = itemType.IsFolder
            ? dependencies.CommandService.AddFolder(Parent, indexInParent, ItemNameAndExtension)
            : dependencies.CommandService.AddFile(Parent, indexInParent, ItemNameAndExtension);
        
        return Task.FromResult(IUserActionExecutionOutcome.Success(newItem, new MoveToRecyclingBinAction(newItem)));
    }
}