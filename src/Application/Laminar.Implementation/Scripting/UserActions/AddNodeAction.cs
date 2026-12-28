using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Exceptions;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct AddNodeAction(IPersistentDictionary data, string? keyOverride = null) : IUserAction
{
    public IPersistentDictionary NodeData { get; } = data;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<IScriptActionDependencies>() is not { NodeGraph: { } nodeGraph, Workspace: { } workspace })
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(IScriptActionDependencies), this)));
        }

        if (keyOverride is not null && nodeGraph.TryGetNode(keyOverride, out _))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }

        var node = workspace.NodeManager.CreateNode(NodeData);
        
        if (nodeGraph.TryAddNode(node, keyOverride) is not { } newNodeKey)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new Exception("Unable to add node to node tree")));
        }
        
        return Task.FromResult(IUserActionExecutionOutcome.Success(new DeleteNodeAction(newNodeKey)));
    }

    public override string ToString() => $"Add Node: {NodeData}";
}
