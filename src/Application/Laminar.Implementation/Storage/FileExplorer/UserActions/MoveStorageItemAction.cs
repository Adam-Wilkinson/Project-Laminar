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
    private readonly IUserActionDataRequest _namingConflictRequest =
        new UserActionDataRequest<NamingConflictResolution>(
            new NameClashOnMoveException(destinationFolder.UserFriendlyName, item.UserFriendlyName));
    
    public IFileSystemItem Target => item;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this));
        }
        
        if (item.ParentFolder is not { } oldFolder) 
            return IUserActionExecutionOutcome.Error(new InvalidOperationException("Cannot move storage item without parent"));
        
        var indexInOldFolder = (await oldFolder.GetOrLoadContentsAsync()).IndexOf(item);
        var destinationFolderContents = await destinationFolder.GetOrLoadContentsAsync();
        var indexInDestinationFolder = targetIndex ?? destinationFolderContents.Count;
        
        if (destinationFolderContents.FirstOrDefault(NameEqualsItemName) is { } clashItem && !Equals(clashItem, item))
        {
            switch (await context.DataRetrievers.GetData(_namingConflictRequest))
            {
                case DataRequestSucceeded<NamingConflictResolution> { Data: NamingConflictResolution.IncrementName }:
                    return await new CompoundAction(new RenameStorageItemAction(item.UserFriendlyName + "(1)", item), this).Execute(context);
                case DataRequestSucceeded<NamingConflictResolution> { Data: NamingConflictResolution.ReplaceItem }:
                    return await new CompoundAction(new MoveToRecyclingBinAction(clashItem), this).Execute(context);
                case DataRequestCancelled:
                    oldFolder.Refresh();
                    destinationFolder.Refresh();
                    return IUserActionExecutionOutcome.Ineffectual();
                case DataRequestUnresolved:
                    return IUserActionExecutionOutcome.Error(new NameClashOnMoveException(destinationFolder.UserFriendlyName, item.UserFriendlyName));
            }
        }

        try
        {
            dependencies.CommandService.Move(item, destinationFolder, indexInDestinationFolder);
        }
        catch (IOException exception)
        {
            oldFolder.Refresh();
            destinationFolder.Refresh();
            return IUserActionExecutionOutcome.Error(exception);
        }

        return IUserActionExecutionOutcome.Success(new MoveStorageItemAction(item, oldFolder, indexInOldFolder));
    }
    
    private bool NameEqualsItemName(IFileSystemItem comparisonItem)
        => item.UserFriendlyName.Equals(comparisonItem.UserFriendlyName, FileSystemPath.RuntimeStringComparison);
}