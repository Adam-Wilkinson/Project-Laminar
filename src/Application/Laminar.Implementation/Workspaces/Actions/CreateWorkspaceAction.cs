using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.Actions;

public readonly struct CreateWorkspaceAction(FileSystemPath newWorkspacePath) : IUserAction
{
    public FileSystemPath NewWorkspacePath => newWorkspacePath;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependencies<WorkspaceActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(
                    new ActionDependencyNotFoundException(typeof(WorkspaceActionDependencies), this)));
        }
        
        dependencies.AllPaths.Value = [.. dependencies.AllPaths.Value, newWorkspacePath];
        return Task.FromResult(IUserActionExecutionOutcome.Success(new RemoveWorkspaceAction()));
    }
}