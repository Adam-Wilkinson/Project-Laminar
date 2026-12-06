using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Enums;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;
using Laminar.Implementation.Storage.FileExplorer.UserActions;

namespace Laminar.Implementation.Workspaces.Actions;

public readonly struct RemoveWorkspaceAction(
    IPersistentValue<List<FileSystemPath>> allPaths,
    FileSystemPath pathToRemove) : IUserAction
{
    private static readonly IUserActionDataRequest ConfirmationRequest =
        new UserActionDataRequest<RemoveWorkspaceConfirmation>(DataRequestType.RemoveWorkspaceConfirmation);
    
    public FileSystemPath PathToRemove => pathToRemove;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context) 
        => await context.DataRetrievers.GetData(ConfirmationRequest) switch
        {
            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.Forget }
                => await new ForgetWorkspaceAction(allPaths, pathToRemove).Execute(context),
            
            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.Delete }
                => await new CompoundAction(
                    new ForgetWorkspaceAction(allPaths, pathToRemove),
                    new MoveToRecyclingBinAction(workspaceRootFolder)).Execute(context),
            
            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.ForgetAndCleanup }
                => throw new InvalidOperationException("I don't know what to do with this"),
            
            DataRequestUnresolved => IUserActionExecutionOutcome.Error(new DeleteRootFolderException(PathToRemove)),
            DataRequestCancelled => IUserActionExecutionOutcome.Cancelled(),
            _ => IUserActionExecutionOutcome.Error(new InvalidCastException())
        };

    private readonly struct ForgetWorkspaceAction(
        IPersistentValue<List<FileSystemPath>> allPaths,
        FileSystemPath pathToRemove) : IUserAction
    {
        public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
        {
            var removalTarget = pathToRemove;
            var countBefore = allPaths.Value.Count;
            allPaths.Value = allPaths.Value.FindAll(x => x != removalTarget);
            return Task.FromResult(allPaths.Value.Count == countBefore
                ? IUserActionExecutionOutcome.Ineffectual()
                : IUserActionExecutionOutcome.Success(new CreateWorkspaceAction(allPaths, removalTarget)));
        }
    }
}