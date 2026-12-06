using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Domain.Exceptions;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.Storage.FileExplorer.UserActions;

internal readonly struct MoveToRecyclingBinAction(IFileSystemItem item) 
    : IUserAction
{
    public IFileSystemItem Target => item;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this)));
        }
        
        item.Refresh();
        return new CompoundAction(
            new RenameStorageItemAction(GetDeletedName(dependencies.FileSystem.GetNameWithoutExtension(item.Path)), item), 
            new MoveStorageItemAction(item, dependencies.RecyclingBin, null)).Execute(context);
    }
    
    private static string GetDeletedName(string name) => $"({DateTime.UtcNow.Ticks}) {name}";
}
