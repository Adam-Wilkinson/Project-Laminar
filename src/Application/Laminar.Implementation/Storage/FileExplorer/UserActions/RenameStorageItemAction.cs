using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.Storage.FileExplorer.UserActions;

internal readonly struct RenameStorageItemAction(
    string newName, 
    IFileSystemItem item) : IUserAction
{
    public IFileSystemItem Target => item;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this)));
        }
        
        var oldName = dependencies.FileSystem.GetNameWithoutExtension(item.Path);
        var itemExtension = dependencies.FileSystem.GetExtension(item.Path);

        if (Equals(oldName, newName))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }
        
        if (item.ParentFolder is not { } parentFolder)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new InvalidOperationException("The storage item does not have a parent")));
        }

        if (newName.ContainsAny(Path.GetInvalidFileNameChars()))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new InvalidStorageItemNameException(newName)));
        }

        var name = newName;
        var actionDependencies = dependencies;
        
        if (parentFolder.GetOrLoadContents().FirstOrDefault(sibling => name.Equals(
                actionDependencies.FileSystem.GetNameWithoutExtension(sibling.Path), FileSystemPath.RuntimeStringComparison)) 
            is { } clash)
        {
            RenameStorageItemAction renameAction = this;
            IFileSystemItem targetItem = item;
            
            return Task.FromResult<IUserActionExecutionOutcome>(new ResolvableError<NamingConflictResolution>
            {
                Exception = new FileWithNameExistsException(newName),
                Resolve = resolution => resolution switch
                {
                    NamingConflictResolution.IncrementName => new AlternativeActionFound(new RenameStorageItemAction(name + " (1)", targetItem)),
                    NamingConflictResolution.ReplaceItem => new AlternativeActionFound(new CompoundAction(new MoveToRecyclingBinAction(clash), renameAction)),
                    _ => throw new InvalidOperationException(),
                },
                OnCancelled = item.Refresh,
            });
        }
        
        try
        {
            dependencies.CommandService.Rename(item, newName + itemExtension);
        }
        catch (IOException exception)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(exception));
        }
        
        return Task.FromResult(IUserActionExecutionOutcome.Success(new RenameStorageItemAction(oldName, item)));
    }
}