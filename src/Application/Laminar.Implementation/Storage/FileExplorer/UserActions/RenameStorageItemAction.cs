using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.Storage.FileExplorer.UserActions;

internal readonly struct RenameStorageItemAction(string newName, IFileSystemItem item) : IUserAction
{
    private readonly IUserActionDataRequest _namingConflictRequest =
        new UserActionDataRequest<NamingConflictResolution>(new NameClashOnRenameException(newName));
    
    public IFileSystemItem Target => item;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<FileBrowserActionDependencies>() is not { } dependencies)
        {
            return IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(FileBrowserActionDependencies), this));
        }
        
        var oldName = dependencies.FileSystem.GetNameWithoutExtension(item.Path);
        var itemExtension = dependencies.FileSystem.GetExtension(item.Path);

        if (Equals(oldName, newName))
        {
            return IUserActionExecutionOutcome.Ineffectual();
        }
        
        if (item.ParentFolder is not { } parentFolder)
        {
            return IUserActionExecutionOutcome.Error(new InvalidOperationException("The storage item does not have a parent"));
        }

        if (newName.ContainsAny(Path.GetInvalidFileNameChars()))
        {
            return IUserActionExecutionOutcome.Error(new InvalidStorageItemNameException(newName));
        }

        var parentFolderContents = await parentFolder.GetOrLoadContentsAsync();
        if (parentFolderContents.FirstOrDefault(ItemIsNamingClash) is { } clashItem)
        {
            switch (await context.DataRetrievers.GetData(_namingConflictRequest))
            {
                case DataRequestSucceeded<NamingConflictResolution> { Data: NamingConflictResolution.IncrementName }:
                    return await new RenameStorageItemAction(newName + "(1)", item).Execute(context);
                case DataRequestSucceeded<NamingConflictResolution> { Data: NamingConflictResolution.ReplaceItem }:
                    return await new CompoundAction(new MoveToRecyclingBinAction(clashItem), this).Execute(context);
                case DataRequestUnresolved:
                    return IUserActionExecutionOutcome.Error(_namingConflictRequest.Exception);
                case DataRequestCancelled:
                    item.Refresh();
                    return IUserActionExecutionOutcome.Ineffectual();
            }
        }
        
        try
        {
            dependencies.CommandService.Rename(item, newName + itemExtension);
        }
        catch (IOException exception)
        {
            return IUserActionExecutionOutcome.Error(exception);
        }
        
        return IUserActionExecutionOutcome.Success(new RenameStorageItemAction(oldName, item));
    }
    
    private bool ItemIsNamingClash(IFileSystemItem comparisonItem)
        => item.UserFriendlyName.Equals(comparisonItem.UserFriendlyName, FileSystemPath.RuntimeStringComparison)
        && !item.Equals(comparisonItem);
}