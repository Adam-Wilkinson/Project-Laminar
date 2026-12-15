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
        nodeGraph.AddNode(node, keyOverride);
        
        if (!nodeGraph.TryGetNodeKey(node, out var key))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new KeyNotFoundException(key)));
        }
        
        return Task.FromResult(IUserActionExecutionOutcome.Success(new DeleteNodeAction(key)));
    }

    public override string ToString() => $"Add Node: {NodeData}";
}
