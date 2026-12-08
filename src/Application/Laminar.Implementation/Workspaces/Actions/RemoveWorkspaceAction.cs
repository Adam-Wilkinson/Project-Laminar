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
        if (context.TryGetRegisteredDependencies<WorkspaceActionDependencies>() is not { } dependencies)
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
                => await new ForgetWorkspaceAction(pathToRemove).Execute(context),

            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.Delete }
                => await new CompoundAction(
                    new ForgetWorkspaceAction(pathToRemove),
                    new MoveToRecyclingBinAction(workspace.RootFolder)).Execute(context),

            DataRequestSucceeded<RemoveWorkspaceConfirmation> { Data: RemoveWorkspaceConfirmation.ForgetAndCleanup }
                => throw new InvalidOperationException("I don't know what to do with this"),

            DataRequestUnresolved => IUserActionExecutionOutcome.Error(new RemoveWorkspaceException(PathToRemove)),
            DataRequestCancelled => IUserActionExecutionOutcome.Ineffectual(),
            _ => IUserActionExecutionOutcome.Error(new InvalidCastException())
        };
    }

    private readonly struct ForgetWorkspaceAction(FileSystemPath pathToRemove) : IUserAction
    {
        public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
        {
            if (context.TryGetRegisteredDependencies<WorkspaceActionDependencies>() is not { AllPaths: var allPaths })
            {
                return Task.FromResult(IUserActionExecutionOutcome.Error(
                    new ActionDependencyNotFoundException(typeof(WorkspaceActionDependencies), this)));
            }
            
            var removalTarget = pathToRemove;
            var countBefore = allPaths.Value.Count;
            allPaths.Value = allPaths.Value.FindAll(x => x != removalTarget);
            return Task.FromResult(allPaths.Value.Count == countBefore
                ? IUserActionExecutionOutcome.Ineffectual()
                : IUserActionExecutionOutcome.Success(new CreateWorkspaceAction(removalTarget)));
        }
    }
}