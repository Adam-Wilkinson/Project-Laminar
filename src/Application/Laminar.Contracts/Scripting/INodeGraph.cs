using System.Diagnostics.CodeAnalysis;
using Laminar.Contracts.Scripting.Connection;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Observables.Collections;
using Laminar.PluginFramework.NodeSystem.Connectors;

namespace Laminar.Contracts.Scripting;

public interface INodeGraph : IDisposable
{
    public event EventHandler? Changed;

    public IReadOnlyCollection<ConnectorConnectionInfo> GetConnectionsTo(IConnector connector);

    public INodeContainer GetParentNode(IConnector connector);

    public bool TryGetNode(string key, [NotNullWhen(true)] out INodeContainer? node);

    public bool TryGetNodeKey(INodeContainer nodeContainer, [NotNullWhen(true)] out string? key);
    
    public INodeUpdates GetUpdates(INodeContainer nodeContainer);
    
    public IReadOnlyObservableList<INodeContainer> Nodes { get; }

    public IReadOnlyObservableList<IConnection> Connections { get; }
    
    public bool ConnectionExists(IConnector firstConnector, IConnector secondConnector, [NotNullWhen(true)] out IConnection? existingConnection);
    
    public IEncodableData PersistentData { get; }
}

public record ConnectorConnectionInfo(IConnection Connection, IConnector OppositeConnector, INodeContainer ConnectedNodeContainer);

public record ConnectionData(string OutputNodeId, int OutputNodeRow, string InputNodeId, int InputNodeRow);

public interface INodeUpdates
{
    public event EventHandler? ConnectionsChanged;
}