using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Contracts.Scripting.Connection;
using Laminar.Implementation.Scripting.UserActions;
using Laminar.PluginFramework.NodeSystem.Connectors;

namespace Laminar.Implementation.Scripting.Connections;

internal class DefaultConnectionBridger : IConnectionBridger
{
    public IUserAction TryGetBridgeAction(IOutputConnector outputConnector, IInputConnector inputConnector, INodeGraph nodeGraph)
    {
        return new EstablishConnectionAction(new Connection(outputConnector, inputConnector, nodeGraph).Data);
    }
}