using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Enums.ActionResolutions;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;
using Laminar.Implementation.Storage.FileExplorer.UserActions;

namespace Laminar.Implementation.Workspaces.Actions;

public readonly struct RemoveWorkspaceAction(FileSystemPath pathToRemove) : IUserAction
{
    private readonly IUserActionDataRequest _confirmationRequest =
        new UserActionDataRequest<RemoveWorkspaceConfirmation>(new RemoveWorkspaceException(pathToRemove));
    
    public FileSystemPath PathToRemove => pathToRemove;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<WorkspaceActionDependencies>() is not { } dependencies)
        {
            return IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(WorkspaceActionDependencies), this));
        }

        if (dependencies.WorkspaceManager.TryGetWorkspace(PathToRemove) is not { } workspace)
        {
            return IUserActionExecutionOutcome.Error(new InvalidOperationException($"Unable to find workspace at path {PathToRemove}"));
        }
        
        return await context.DataRetrievers.GetData(_confirmationRequest) switch
        {
            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.Forget }
                => await new ForgetWorkspaceAction(pathToRemove, false).Execute(context),

            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.Delete }
                => await new CompoundAction(
                    new ForgetWorkspaceAction(pathToRemove, false),
                    new MoveToRecyclingBinAction(workspace.RootFolder)).Execute(context),

            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.ForgetAndCleanup }
                => await new ForgetWorkspaceAction(pathToRemove, true).Execute(context),

            DataRequestUnresolved => IUserActionExecutionOutcome.Error(new RemoveWorkspaceException(PathToRemove)),
            DataRequestCancelled => IUserActionExecutionOutcome.Ineffectual(),
            _ => IUserActionExecutionOutcome.Error(new InvalidCastException())
        };
    }
}