using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Laminar.Contracts.Base;
using Laminar.Contracts.Scripting;
using Laminar.Contracts.Scripting.Connection;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Domain.Exceptions;
using Laminar.Domain.Observables.Collections;
using Laminar.Implementation.Scripting.Connections;
using Laminar.PluginFramework.NodeSystem.Connectors;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Scripting;

internal class WritableNodeGraph : IWritableNodeGraph
{
    public const string NodeCollectionKey = "Nodes";
    
    private readonly ILogger<WritableNodeGraph> _logger;
    
    private readonly Dictionary<IConnector, ConnectorInformation> _connectorsInformation = [];
    private readonly Dictionary<INodeContainer, NodeInformation> _nodesInformation = [];
    private readonly Dictionary<string, INodeContainer> _nodesDictionary = [];
    private readonly ObservableList<Connection> _connections = [];
    private readonly ObservableList<INodeContainer> _nodes = [];
    private readonly IPersistentDictionary _persistentNodes;
    private readonly IPersistentList _persistentConnections;
    
    public WritableNodeGraph(
        IPersistentDictionary persistentDictionary, 
        IWorkspace workspace,
        ILogger<WritableNodeGraph> logger,
        IExceptionHandler exceptionHandler,
        IEnumerable<INodeContainer>? nodes = null, 
        IEnumerable<IConnection>? connections = null)
    {
        PersistentData = persistentDictionary;
        _logger = logger;

        _persistentNodes = persistentDictionary[NodeCollectionKey].GetOrCreateCollection<IPersistentDictionary>();
        foreach (var (key, dataPoint) in _persistentNodes)
        {
            TryAddNode(workspace.NodeManager.CreateNode(dataPoint.GetOrCreateCollection<IPersistentDictionary>()), key);
        }

        if (nodes is not null)
        {
            foreach (var node in nodes)
            {
                TryAddNode(node);
            }   
        }

        _persistentConnections = persistentDictionary["Connections"].GetOrCreateCollection<IPersistentList>();

        int i = 0;
        while (i < _persistentConnections.Count)
        {
            try
            {
                var connectionData = _persistentConnections.GetValueOrThrow<ConnectionData>(i);
                if (!Connection.TryCreateFromData(connectionData, this, out var connection))
                {
                    throw new DeserializationError(new InvalidOperationException("Unable to deserialize connection"), typeof(Connection));
                }
                
                if (!TryConnectWithoutSerializing(connection.OutputConnector, connection.InputConnector, out _))
                {
                    throw new CouldNotConnectException(connection.OutputConnector, connection.InputConnector);
                }

                i++;
            }
            catch (DeserializationError ex) 
            {
                exceptionHandler.OnException(ex);
                _persistentConnections.RemoveAt(i);
            }
            catch (CouldNotConnectException ex) 
            {
                exceptionHandler.OnException(ex);
                _persistentConnections.RemoveAt(i);
            }
        }
        
        if (connections is not null)
        {
            foreach (var connection in connections)
            {
                TryConnect(connection.OutputConnector, connection.InputConnector, out _);
            }
        }
    }
    
    public event EventHandler? Changed;
    
    public IReadOnlyCollection<ConnectorConnectionInfo> GetConnectionsTo(IConnector connector) => GetConnectorInformation(connector).Connections.Values;

    public INodeContainer GetParentNode(IConnector connector) => GetConnectorInformation(connector).Owner;
    
    public bool TryGetNode(string key, [NotNullWhen(true)] out INodeContainer? node) => _nodesDictionary.TryGetValue(key, out node);

    public bool TryGetNodeKey(INodeContainer nodeContainer, [NotNullWhen(true)] out string? key)
    {
        if (_nodesInformation.TryGetValue(nodeContainer, out var nodeInfo))
        {
            key = nodeInfo.DictionaryKey;
            return true;
        }

        key = null;
        return false;
    }

    public INodeUpdates GetUpdates(INodeContainer nodeContainer) => _nodesInformation[nodeContainer].Updates;

    public IReadOnlyObservableList<INodeContainer> Nodes => _nodes;

    public IReadOnlyObservableList<IConnection> Connections => field ??= _connections.ObservableMap(IConnection (Connection x) => x);
    
    public IEncodableData PersistentData { get; }
    
    public string? TryAddNode(INodeContainer nodeContainer, string? dictionaryKey = null)
    {
        if (_nodesInformation.TryGetValue(nodeContainer, out var nodeInformation))
        {
            return dictionaryKey is null || dictionaryKey == nodeInformation.DictionaryKey
                ? nodeInformation.DictionaryKey
                : null;
        }
        
        var rowsChangedSubscription = nodeContainer.Rows.SubscribeForEach(
            addedRow =>
            {
                if (addedRow.InputConnector is not null) 
                    _connectorsInformation.Add(addedRow.InputConnector, new ConnectorInformation(nodeContainer, []));

                if (addedRow.OutputConnector is not null) 
                    _connectorsInformation.Add(addedRow.OutputConnector, new ConnectorInformation(nodeContainer, []));
            }, 
            removedRow =>
            {
                if (removedRow.InputConnector is not null) 
                    _connectorsInformation.Remove(removedRow.InputConnector);

                if (removedRow.OutputConnector is not null) 
                    _connectorsInformation.Remove(removedRow.OutputConnector);
            });
        
        dictionaryKey ??= Guid.NewGuid().ToString();
        
        _nodes.Add(nodeContainer);
        _nodesDictionary.Add(dictionaryKey, nodeContainer);
        _nodesInformation[nodeContainer] = new NodeInformation(rowsChangedSubscription, new NodeUpdates(), dictionaryKey);
        _persistentNodes[dictionaryKey].GetOrCreateCollection(nodeContainer.PersistentData);
        
        Changed?.Invoke(this, EventArgs.Empty);
        return dictionaryKey;
    }

    public bool DeleteNode(INodeContainer nodeContainer)
    {
        if (_nodesInformation.Remove(nodeContainer, out var info))
        {
            info.RowsChangedSubscription.Dispose();
            _nodesDictionary.Remove(info.DictionaryKey);
            _persistentNodes.Remove(info.DictionaryKey);
        }
        
        if (!_nodes.Contains(nodeContainer)) return false;
        _nodes.Remove(nodeContainer);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool ContainsNode(INodeContainer nodeContainer) => _nodesInformation.ContainsKey(nodeContainer);

    public bool TryConnect(IOutputConnector outputConnector, IInputConnector inputConnector, [NotNullWhen(true)] out IConnection? connection)
    {
        if (!TryConnectWithoutSerializing(outputConnector, inputConnector, out var connectionInternal))
        {
            connection = null;
            return false;
        }

        _persistentConnections.AddNext().GetValueOrInitialize(connectionInternal.Data, deserializationContext: this);
        connection = connectionInternal;
        return true;
    }

    private bool TryConnectWithoutSerializing(IOutputConnector outputConnector, IInputConnector inputConnector,
        [NotNullWhen(true)] out Connection? connection)
    {
        if (ConnectionExists(outputConnector, inputConnector, out var existingConnection) && existingConnection is Connection typedConnection)
        {
            connection = typedConnection;
            return true;
        }
        
        if (!outputConnector.CanConnectTo(inputConnector) && !inputConnector.CanConnectTo(outputConnector))
        {
            connection = null;
            return false;
        }

        Connection newConnection = new(outputConnector, inputConnector, this);
        var inputInfo = GetConnectorInformation(inputConnector);
        var outputInfo = GetConnectorInformation(outputConnector);
        
        inputInfo.Connections.Add(outputConnector, new ConnectorConnectionInfo(newConnection, outputConnector, outputInfo.Owner));
        outputInfo.Connections.Add(inputConnector, new ConnectorConnectionInfo(newConnection, inputConnector, inputInfo.Owner));

        _connections.Add(newConnection);
        
        _nodesInformation[inputInfo.Owner].Updates.OnConnectionsChanged();
        _nodesInformation[outputInfo.Owner].Updates.OnConnectionsChanged();
        
        Changed?.Invoke(this, EventArgs.Empty);

        connection = newConnection;
        return true;
    }

    public bool ConnectionExists(IConnector firstConnector, IConnector secondConnector,
        [NotNullWhen(true)] out IConnection? existingConnection)
    {
        if (!_connectorsInformation.TryGetValue(firstConnector, out var firstInfo) ||
            !_connectorsInformation.TryGetValue(secondConnector, out var secondInfo))
        {
            existingConnection = null;
            return false;
        }
        
        if (firstInfo.Connections.TryGetValue(secondConnector, out var info))
        {
            existingConnection = info.Connection;
            return true;
        }

        if (secondInfo.Connections.TryGetValue(firstConnector, out info))
        {
            _logger.LogWarning("Node tree found connection in one direction but not the other, this script is in an error state");
            existingConnection = info.Connection;
            return true;
        }
        
        existingConnection = null;
        return false;
    }

    public bool SeverConnection(IOutputConnector outputConnector, IInputConnector inputConnector)
    {
        if (!ConnectionExists(outputConnector, inputConnector, out _)) return false;

        var inputInfo = GetConnectorInformation(inputConnector);
        var outputInfo = GetConnectorInformation(outputConnector);
        
        Debug.Assert(Equals(inputInfo.Connections[outputConnector].Connection, outputInfo.Connections[inputConnector].Connection));
        var brokenConnector = inputInfo.Connections[outputConnector].Connection;

        inputInfo.Connections.Remove(outputConnector);
        outputInfo.Connections.Remove(inputConnector);
        
        _nodesInformation[inputInfo.Owner].Updates.OnConnectionsChanged();
        _nodesInformation[outputInfo.Owner].Updates.OnConnectionsChanged();

        var persistentValueIndex = _persistentConnections.FirstIndexWhere(x =>
            x.MaterializedValue is IPersistentValue<ConnectionData> { Value: var foundConnectionData } &&
            Connection.TryCreateFromData(foundConnectionData, this, out var foundConnection) &&
            Equals(foundConnection.InputConnector, inputConnector) &&
            Equals(foundConnection.OutputConnector, outputConnector));
        
        _persistentConnections.RemoveAt(persistentValueIndex);
        _connections.Remove((Connection)brokenConnector);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Dispose()
    {
        while (_nodesInformation.Count > 0)
        {
            var firstNode = _nodesInformation.First();
            firstNode.Value.RowsChangedSubscription.Dispose();
            _nodesInformation.Remove(firstNode.Key);
            _nodesDictionary.Remove(firstNode.Value.DictionaryKey);
        }
    }

    private ConnectorInformation GetConnectorInformation(IConnector connector) => _connectorsInformation[connector];
    
    private record ConnectorInformation(INodeContainer Owner, Dictionary<IConnector, ConnectorConnectionInfo> Connections);

    private record NodeInformation(IDisposable RowsChangedSubscription, NodeUpdates Updates, string DictionaryKey);
    
    private class NodeUpdates : INodeUpdates
    {
        public void OnConnectionsChanged() => ConnectionsChanged?.Invoke(this, EventArgs.Empty);
        
        public event EventHandler? ConnectionsChanged;
    }
}
