using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.Actions;

public readonly struct RemoveWorkspaceAction(
    IPersistentValue<List<FileSystemPath>> allPaths,
    FileSystemPath pathToRemove) : IUserAction
{
    public FileSystemPath PathToRemove => pathToRemove;
    
    public Task<IUserActionExecutionOutcome> Execute()
    {
        var removalTarget = pathToRemove;
        var countBefore = allPaths.Value.Count;
        allPaths.Value = allPaths.Value.FindAll(x => x != removalTarget);
        return Task.FromResult(allPaths.Value.Count == countBefore
            ? IUserActionExecutionOutcome.Ineffectual()
            : IUserActionExecutionOutcome.Success(new CreateWorkspaceAction(allPaths, removalTarget)));
    }
}