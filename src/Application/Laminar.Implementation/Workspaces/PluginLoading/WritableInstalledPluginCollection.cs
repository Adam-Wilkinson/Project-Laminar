using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Laminar.Contracts.Base;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Observables.Collections;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class WritableInstalledPluginCollection(
    IWorkspace hostWorkspace,
    IExceptionHandler exceptionHandler) 
    : IWritableInstalledPluginCollection
{
    private readonly ObservableDictionary<string, IPluginInstallation> _userInstalledPluginsById = [];
    private readonly Dictionary<string, IObservableValue<SemanticVersion?>> _pluginVersionObservables = [];
    
    private InstalledPluginModificationScope ModificationScope => field ??= new(this, hostWorkspace, exceptionHandler);

    public IEnumerator<string> GetEnumerator() => _userInstalledPluginsById.Keys.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public int Count => _userInstalledPluginsById.Count;
    
    public IEnumerable<VersionedPluginId> GetVersionedPlugins() => _userInstalledPluginsById.Values.Select(x => x.PluginId);
    
    public event EventHandler<string>? ItemAdded
    {
        add => _userInstalledPluginsById.Keys.ItemAdded += value;
        remove => _userInstalledPluginsById.Keys.ItemAdded -= value;
    }
    
    public event EventHandler<string>? ItemRemoved    
    {
        add => _userInstalledPluginsById.Keys.ItemRemoved += value;
        remove => _userInstalledPluginsById.Keys.ItemRemoved -= value;
    }
    
    public event PluginChangedEventHandler? Changed
    {
        add => ModificationScope.Changed += value;
        remove => ModificationScope.Changed -= value;
    }
    
    public bool Contains(string value) => _userInstalledPluginsById.ContainsKey(value);
    
    public IReadOnlyObservableValue<SemanticVersion?> GetPluginVersionObservable(string pluginId)
    {
        if (_pluginVersionObservables.TryGetValue(pluginId, out var pluginVersionObservable))
        {
            return pluginVersionObservable;
        }

        var newObservable = new ObservableValue<SemanticVersion?>(
            _userInstalledPluginsById.TryGetValue(pluginId, out var installation) ? installation.PluginId.Version : null);
        _pluginVersionObservables.Add(pluginId, newObservable);
        return newObservable;
    }

    public SemanticVersion? GetPluginVersion(string pluginId) => TryGetInstallation(pluginId, out var installation)
        ? installation.PluginId.Version
        : null;
    
    public bool TryGetInstallation(string pluginId, [MaybeNullWhen(false)] out IPluginInstallation installation)
        => _userInstalledPluginsById.TryGetValue(pluginId, out installation);
    
    public void Add(IPluginInstallation installation)
    {
        var pluginName = installation.PluginId.Name;
        _userInstalledPluginsById.Add(pluginName, installation);
        ModificationScope.RecordChange(pluginName, PluginChangedType.Added);
        
        if (_pluginVersionObservables.TryGetValue(pluginName, out var pluginVersionObservable))
        {
            pluginVersionObservable.Value = installation.PluginId.Version;
        }
    }

    public bool Remove(string pluginId, [MaybeNullWhen(false)] out IPluginInstallation installation)
    {
        if (!_userInstalledPluginsById.Remove(pluginId, out installation))
            return false;
        
        ModificationScope.RecordChange(pluginId, PluginChangedType.Removed);
        
        if (_pluginVersionObservables.TryGetValue(pluginId, out var pluginVersionObservable))
        {
            pluginVersionObservable.Value = null;
        }
        
        return true;
    }

    public IDisposable CreateModificationScope() => ModificationScope.IncrementDepth();
    
    private sealed class InstalledPluginModificationScope(
        WritableInstalledPluginCollection owner,
        IWorkspace hostWorkspace, 
        IExceptionHandler exceptionHandler)
    {
        private readonly Dictionary<string, PluginChangedType> _changes = [];
        private int _depth;

        public event PluginChangedEventHandler? Changed;
        
        public IDisposable IncrementDepth()
        {
            _depth++;
            return new ModificationScopeToken(this);
        }
        
        public void RecordChange(string plugin, PluginChangedType changeType)
        {
            if (_depth == 0)
            {
                TryInvokeChange(plugin, changeType);
                return;
            }
            
            if (_changes.TryAdd(plugin, changeType)) return;
            
            var previousChange = _changes[plugin];

            switch ((previousChange, changeType))
            {
                case (PluginChangedType.Added, PluginChangedType.Removed):
                    _changes.Remove(plugin);
                    return;
                case (PluginChangedType.Removed, PluginChangedType.Added):
                    _changes[plugin] = PluginChangedType.Changed;
                    return;
                default:
                    _changes[plugin] = changeType;
                    break;
            }
        }
        
        private void DecrementDepth()
        {
            if (_depth <= 0)
                return;

            _depth--;

            if (_depth != 0 || _changes.Count == 0)
                return;

            PublishChanges();
        }
        
        private void PublishChanges()
        {
            var changes = _changes.ToArray();
            _changes.Clear();

            foreach (var change in changes)
            {
                TryInvokeChange(change.Key, change.Value);
            }
        }
        
        private void TryInvokeChange(string pluginId, PluginChangedType changeType)
        {
            var args = new PluginChangedEventArgs
            {
                ChangedWorkspace = hostWorkspace,
                PluginId = pluginId,
                ChangeType = changeType
            };

            var handlers = Changed?.GetInvocationList();

            if (handlers is null)
                return;

            foreach (var handler in handlers)
            {
                if (handler is not PluginChangedEventHandler typedHandler)
                {
                    continue;
                }
                
                try
                {
                    typedHandler(owner, args);
                }
                catch (Exception ex)
                {
                    exceptionHandler.OnException(ex);
                }
            }
        }
        
        private sealed class ModificationScopeToken(InstalledPluginModificationScope scope) : IDisposable
        {
            private InstalledPluginModificationScope? _scope = scope;

            public void Dispose()
            {
                Interlocked.Exchange(ref _scope, null)?.DecrementDepth();
            }
        }
    }
}