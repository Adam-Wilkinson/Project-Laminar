using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting.Connection;
using Laminar.Domain.Exceptions;
using Laminar.Implementation.Base.ActionSystem;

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

        if (!nodeGraph.TryGetNode(NodeKey, out var node))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }

        List<IConnection>? connections = null;
        foreach (var row in node.Rows)
        {
            if (row.InputConnector is { } inputConnector)
            {
                foreach (var connectionInfo in nodeGraph.GetConnectionsTo(inputConnector))
                {
                    connections ??= [];
                    connections.Add(connectionInfo.Connection);
                }
            }

            if (row.OutputConnector is { } outputConnector)
            {
                foreach (var connectionInfo in nodeGraph.GetConnectionsTo(outputConnector))
                {
                    connections ??= [];
                    connections.Add(connectionInfo.Connection);
                }
            }
        }

        if (connections is not null)
        {
            return new CompoundAction([.. connections.Select(x => new SeverConnectionAction(x.Data)), this])
                .Execute(context);
        }
        
        if (!nodeGraph.DeleteNode(node))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }

        return Task.FromResult(IUserActionExecutionOutcome.Success(new AddNodeAction(node.PersistentData, NodeKey)));
    }

    public override string ToString() => $"Delete Node: {NodeKey}";
}
