using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Domain.Exceptions;
using Laminar.Implementation.Scripting.Connections;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct SeverConnectionAction(ConnectionData connectionData) : IUserAction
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
        
        if (!nodeGraph.ConnectionExists(connection.OutputConnector, connection.InputConnector, out _))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }
        
        nodeGraph.SeverConnection(connection.OutputConnector, connection.InputConnector);
        return Task.FromResult(IUserActionExecutionOutcome.Success(new EstablishConnectionAction(connectionData)));
    }
  
    public override string ToString() => $"Sever connection";
}
