using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.Storage.FileExplorer.UserActions;

internal readonly struct MoveStorageItemAction(
     IFileSystemItem item, 
     IFileSystemFolder destinationFolder,
     int? targetIndex)
     : IUserAction
{
    public IFileSystemItem Target => item;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this)));
        }
        
        if (item.ParentFolder is not { } oldFolder) 
            return Task.FromResult(IUserActionExecutionOutcome.Error(new InvalidOperationException("Cannot move storage item without parent")));
        
        var indexInOldFolder = oldFolder.GetOrLoadContents().IndexOf(item);
        var indexInDestinationFolder = targetIndex ?? destinationFolder.GetOrLoadContents().Count;
     
        if (destinationFolder.GetOrLoadContents().FirstOrDefault(NameEqualsItemName) is { } clash && !Equals(clash, item))
        {
            FileBrowserActionDependencies actionDependencies = dependencies;
            MoveStorageItemAction moveAction = this;
            IFileSystemItem targetItem = item;
            IFileSystemFolder destination = destinationFolder;
            
            return Task.FromResult<IUserActionExecutionOutcome>(new ResolvableError<NamingConflictResolution> 
            {
                Exception = new DestinationContainsItemOfThatNameException(destinationFolder.UserFriendlyName, item.UserFriendlyName),
                Resolve = resolution => resolution switch
                {
                    NamingConflictResolution.ReplaceItem => new AlternativeActionFound(new CompoundAction(new MoveToRecyclingBinAction(clash), moveAction)),
                    NamingConflictResolution.IncrementName => new AlternativeActionFound(new CompoundAction(
                        new RenameStorageItemAction(actionDependencies.FileSystem.GetNameWithoutExtension(targetItem.Path) + " (1)", targetItem), moveAction)),
                    _ => throw new InvalidOperationException(),
                },
                OnCancelled = () =>
                {
                    oldFolder.Refresh();
                    destination.Refresh();
                }
            });
        }

        try
        {
            dependencies.CommandService.Move(item, destinationFolder, indexInDestinationFolder);
        }
        catch (IOException exception)
        {
            oldFolder.Refresh();
            destinationFolder.Refresh();
            return Task.FromResult(IUserActionExecutionOutcome.Error(exception));
        }

        return Task.FromResult(IUserActionExecutionOutcome.Success(new MoveStorageItemAction(item, oldFolder, indexInOldFolder)));
    }
    
    private bool NameEqualsItemName(IFileSystemItem comparisonItem)
        => item.UserFriendlyName.Equals(comparisonItem.UserFriendlyName, FileSystemPath.RuntimeStringComparison);
}