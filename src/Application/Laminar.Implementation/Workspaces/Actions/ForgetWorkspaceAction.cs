using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.Actions;

public readonly struct ForgetWorkspaceAction(FileSystemPath pathToRemove, bool deleteWorkspaceData) : IUserAction
{
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<WorkspaceActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(
                new ActionDependencyNotFoundException(typeof(WorkspaceActionDependencies), this)));
        }
            
        var removalTarget = pathToRemove;
        var countBefore = dependencies.AllPaths.Value.Count;
        dependencies.AllPaths.Value = dependencies.AllPaths.Value.FindAll(x => x != removalTarget);

        if (deleteWorkspaceData)
        {
            dependencies.FileSystem.Delete(pathToRemove);
        }
        
        return Task.FromResult(dependencies.AllPaths.Value.Count == countBefore
            ? IUserActionExecutionOutcome.Ineffectual()
            : IUserActionExecutionOutcome.Success(new CreateWorkspaceAction(removalTarget)));
    }
}