using Laminar.Avalonia.ViewModels;
using Laminar.Avalonia.ViewModels.Services;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;

namespace Laminar.Avalonia.Localizers;

public class UserPromptDataRetriever(DialogService dialogService) : IUserActionDataRetriever
{
    private static readonly ValueDialogOption<NamingConflictResolution> ReplaceExistingFile = new(NamingConflictResolution.ReplaceItem, "Replace file");
    private static readonly ValueDialogOption<NamingConflictResolution> IncrementFileName = new(NamingConflictResolution.IncrementName, "Increment name");

    public Task<IUserActionDataResult> GetData(IUserActionDataRequest dataRequest) => dataRequest switch
    {
        UserActionDataRequest<NamingConflictResolution> { Exception: NameClashOnRenameException e } 
            => GetTypedData<NamingConflictResolution>(new LaminarDialogViewModel
            {
                Options = [DialogOption.Cancel, ReplaceExistingFile, IncrementFileName],
                Title = "Rename error",
                Message = $"A file with the name '{e.Name}' already exists in that folder",
                SelectedOptionIndex = 2,
                CancelledOptionIndex = 0,
            }),
        UserActionDataRequest<NamingConflictResolution> { Exception: NameClashOnMoveException e } 
            => GetTypedData<NamingConflictResolution>(new LaminarDialogViewModel
            {
                Options = [DialogOption.Cancel, ReplaceExistingFile, IncrementFileName],
                Title = "Error moving item",
                Message = $"Destination folder '{e.DestinationFolder}' already contains an item of name '{e.ItemName}'",
                SelectedOptionIndex = 2,
                CancelledOptionIndex = 0,
            }),
        UserActionDataRequest<RemoveWorkspaceConfirmation> { Exception: RemoveWorkspaceException e } 
            => GetTypedData<RemoveWorkspaceConfirmation>(new LaminarDialogViewModel
            {
                Options = [
                    DialogOption.Cancel, 
                    DialogOption.WithValue(RemoveWorkspaceConfirmation.Forget, "Forget root folder"),
                    DialogOption.WithValue(RemoveWorkspaceConfirmation.Delete, "Delete permanently")],
                Message = $"You are attempting to delete the root folder '{e.FolderPath.NameAndExtension}'. This will permanently delete this folder and all its children.\r\n\r\nYou can also remove this folder from Project: Laminar without deleting it from your file system",
                AdditionalCheckboxText = "Also delete Project: Laminar information files",
                AdditionalCheckboxChecked = true,
                SelectedOptionIndex = 1,
                CancelledOptionIndex = 0,
            }, (answer, isChecked) => (answer, isChecked) switch
            {
                (RemoveWorkspaceConfirmation.Delete, _) => RemoveWorkspaceConfirmation.Delete,
                (RemoveWorkspaceConfirmation.Forget, true) => RemoveWorkspaceConfirmation.ForgetAndCleanup,
                (RemoveWorkspaceConfirmation.Forget, false) => RemoveWorkspaceConfirmation.Forget,
                _ => throw new ArgumentOutOfRangeException(nameof(answer))
            }),
        _ => Task.FromResult<IUserActionDataResult>(new DataRequestUnresolved()),
    };

    private async Task<IUserActionDataResult> GetTypedData<T>(
        LaminarDialogViewModel dialog,
        Func<T, bool, T>? isCheckedFilter = null)
    {
        var parameterDialogOption = await dialogService.PromptUserResponse(dialog);
        if (parameterDialogOption is ValueDialogOption<T> typedCorrectly)
        {
            var result = isCheckedFilter is null
                ? typedCorrectly.Value
                : isCheckedFilter(typedCorrectly.Value, dialog.AdditionalCheckboxChecked);
            
            return new DataRequestSucceeded<T>(result);
        }

        if (parameterDialogOption == DialogOption.Cancel)
        {
            return new DataRequestCancelled();
        }

        throw new InvalidOperationException();
    }
}
