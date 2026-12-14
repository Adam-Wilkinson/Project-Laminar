using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Domain.Exceptions;
using Laminar.Implementation.Base.ActionSystem;
using Laminar.Implementation.Scripting.Connections;
using Laminar.PluginFramework.NodeSystem.Connectors;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct EstablishConnectionAction(ConnectionData connectionData) : IUserAction
{
    public ConnectionData ConnectionData => connectionData;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<IScriptActionDependencies>() is not { NodeGraph: { } nodeGraph })
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(IScriptActionDependencies), this)));
        }
        
        if (!Connection.TryCreateFromData(connectionData, nodeGraph, out var connection))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new InvalidOperationException("Unable to find connectors")));
        }

        var inputConnector = connection.InputConnector;
        var outputConnector = connection.OutputConnector;
        
        if (nodeGraph.ConnectionExists(inputConnector, outputConnector, out _))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }
        
        if (!outputConnector.CanConnectTo(inputConnector) && !inputConnector.CanConnectTo(outputConnector))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new CouldNotConnectException(outputConnector, inputConnector)));
        }
        
        List<IUserAction> totalRequiredActions = [];
        if (inputConnector.Flags.HasFlag(ConnectorFlags.ConnectionsSaturated)
            && nodeGraph.GetConnectionsTo(inputConnector).FirstOrDefault()?.Connection.Data is { } problemOutputConnection)
        {
            totalRequiredActions.Add(new SeverConnectionAction(problemOutputConnection));
        }

        if (outputConnector.Flags.HasFlag(ConnectorFlags.ConnectionsSaturated)
            && nodeGraph.GetConnectionsTo(outputConnector).FirstOrDefault()?.Connection.Data is { } problemInputConnection)
        {
            totalRequiredActions.Add(new SeverConnectionAction(problemInputConnection));
        }

        if (totalRequiredActions.Count == 0)
        {
            return Task.FromResult(nodeGraph.TryConnect(outputConnector, inputConnector, out _)
                ? IUserActionExecutionOutcome.Success(new SeverConnectionAction(connectionData))
                : IUserActionExecutionOutcome.Error(new CouldNotConnectException(outputConnector, inputConnector)));
        }
        
        totalRequiredActions.Add(this);
        return new CompoundAction(totalRequiredActions).Execute(context);
    }

    public override string ToString() => $"Establish Connection";
}
