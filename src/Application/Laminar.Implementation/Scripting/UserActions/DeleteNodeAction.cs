using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Exceptions;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct DeleteNodeAction(string nodeKey) : IUserAction
{
    public string NodeKey => nodeKey;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<IScriptActionDependencies>() is not { NodeGraph: { } nodeGraph })
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(IScriptActionDependencies), this)));
        }

        if (!nodeGraph.TryGetNode(NodeKey, out var node) || !nodeGraph.DeleteNode(node))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }

        return Task.FromResult(IUserActionExecutionOutcome.Success(new AddNodeAction(node.PersistentData, NodeKey)));
    }

    public override string ToString() => $"Delete Node: {NodeKey}";
}
