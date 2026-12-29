using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct MoveNodeAction(string nodeKey, Point locationDelta) : IUserAction
{
    public Point LocationDelta { get; } = locationDelta;

    public string NodeKey => nodeKey;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<IScriptActionDependencies>() is not { NodeGraph: { } nodeGraph })
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(IScriptActionDependencies), this)));
        }

        if (!nodeGraph.TryGetNode(nodeKey, out var node))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new InvalidOperationException("Unable to find node")));
        }
        
        node.Location.Value += LocationDelta;
        return Task.FromResult(IUserActionExecutionOutcome.Success(new MoveNodeAction(nodeKey, -LocationDelta)));
    }

    public override string ToString() => $"Move Node";
}