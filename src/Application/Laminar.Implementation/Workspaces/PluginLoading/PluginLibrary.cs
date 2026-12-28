using Laminar.Contracts.Base;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Extensions;
using Laminar.Domain.Observables.Collections;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginLibrary(IExceptionHandler exceptionHandler) : IPluginLibrary
{
    private readonly ObservableList<SourceEntry> _pluginSources = [];
    private readonly Dictionary<string, PluginInfo> _pluginInfos = [];
    private readonly ObservableList<IPluginInfo> _loadedPlugins = [];
    private readonly ObservableList<SourceEntry> _loadingSources = [];
    private readonly SourceChangeSignal _sourcesChange = new();
    private readonly Lock _lock = new();
    
    public IReadOnlyObservableList<IPluginSource> Sources => field ??= _pluginSources.ObservableMap(x => x.Source);

    public IReadOnlyObservableList<IPluginSource> CurrentlyLoadingSources => field ??= _loadingSources.ObservableMap(x => x.Source);
    
    public IReadOnlyObservableList<IPluginInfo> LoadedPlugins => _loadedPlugins;
    
    public async Task AddSource(IPluginSource source)
    {
        SourceEntry? newEntry;
        lock (_lock)
        {
            if (_pluginSources.Any(entry => ReferenceEquals(entry.Source, source)))
                return;

            newEntry = new SourceEntry(source);
            _pluginSources.Add(newEntry);
            _loadingSources.Add(newEntry);
            _sourcesChange.Notify(_pluginSources.IndexOf(newEntry));
        }

        try
        {
            await foreach (var pluginId in newEntry.Source.Reload(newEntry.LoadingCancellationToken))
            {
                lock (_lock)
                {
                    if (newEntry.HasBeenRemoved)
                        break;

                    if (!newEntry.LoadedPlugins.Add(pluginId))
                        continue;
                    
                    if (!_pluginInfos.TryGetValue(pluginId.Name, out var pluginInfo))
                    {
                        pluginInfo = new PluginInfo(pluginId.Name);
                        _loadedPlugins.Add(pluginInfo);
                        _pluginInfos.Add(pluginId.Name, pluginInfo);
                    }

                    pluginInfo.AddVersion(pluginId.Version, source);
                }
            }
        }
        catch (OperationCanceledException) when (newEntry.LoadingCancellationToken.IsCancellationRequested)
        {
            // Expected cancellation because the source was removed.
        }
        catch (Exception ex)
        {
            RemoveSource(newEntry);
            await exceptionHandler.OnExceptionAsync(ex);
        }
        finally
        {
            lock (_lock)
            {
                _loadingSources.Remove(newEntry);
                newEntry.OnLoadingFinished();
            } 
        }
    }

    public void RemoveSource(IPluginSource pluginSource)
    {
        SourceEntry? entry;
        lock (_lock)
        {
            entry = _pluginSources.FirstOrDefault(x => ReferenceEquals(pluginSource, x.Source));
        }

        if (entry is null) return;
        RemoveSource(entry);
    }
    
    private void RemoveSource(SourceEntry removedEntry)
    {
        lock (_lock)
        {
            var index = _pluginSources.IndexOf(removedEntry);
            if (index < 0) return;
            
            removedEntry.HasBeenRemoved = true;
            
            foreach (var (id, version) in removedEntry.LoadedPlugins)
            {
                if (!_pluginInfos.TryGetValue(id, out var masterInfo))
                {
                    continue;
                }

                masterInfo.RemoveVersion(version, removedEntry.Source);
                if (masterInfo.AllVersions.Count == 0)
                {
                    _pluginInfos.Remove(id);
                    _loadedPlugins.Remove(masterInfo);
                }
            }
            
            removedEntry.LoadedPlugins.Clear();
            _pluginSources.Remove(removedEntry);
            _loadingSources.Remove(removedEntry);
            _sourcesChange.Notify(index);
            removedEntry.CancelLoading();
        }
    }

    public bool ChangeSourcePriority(IPluginSource source, int newPriority)
    {
        lock (_lock)
        {
            var index = _pluginSources.FindIndex(x => ReferenceEquals(x.Source, source));
            if (index == -1) return false;
            if (newPriority < 0 || newPriority >= _pluginSources.Count) return false;
            if (newPriority == index) return true;
            
            var lowestAffectedPriority = Math.Min(index, newPriority);
            _pluginSources.Move(index, newPriority);
            _sourcesChange.Notify(lowestAffectedPriority);   
            return true;
        }
    }

    public async Task<IPluginSource?> GetPluginSourceOrNull(VersionedPluginId pluginId, CancellationToken ct = default)
    {
        var i = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            SourceEntry entry;
            Task<int> sourcesChangedTask;
            lock (_lock)
            {
                if (i >= _pluginSources.Count)
                    return null;

                entry = _pluginSources[i];
                sourcesChangedTask = _sourcesChange.Completion;
            }

            var pluginLoadTask = entry.LoadingTask;

            await Task.WhenAny(sourcesChangedTask, pluginLoadTask).WaitAsync(ct);

            var sourceHasPlugin = pluginLoadTask.IsCompletedSuccessfully && entry.Source.HasPlugin(pluginId);
            lock (_lock)
            {
                if (!entry.HasBeenRemoved && sourceHasPlugin)
                    return entry.Source;

                if (pluginLoadTask.IsCompleted)
                    i++;

                if (sourcesChangedTask.IsCompleted && sourcesChangedTask.Result <= i) 
                    i = sourcesChangedTask.Result;
            }
        }
    }
    
    private sealed class SourceChangeSignal
    {
        private TaskCompletionSource<int> _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        
        public Task<int> Completion => _completionSource.Task;

        public void Notify(int lowestAffectedIndex)
        {
            var previous = _completionSource;
            _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
            previous.TrySetResult(lowestAffectedIndex);
        }
    }
    
    private sealed class SourceEntry(IPluginSource source)
    {
        private readonly TaskCompletionSource _loadingCompletionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource _cancellationTokenSource = new();
        private readonly Lock _lifecycleLock = new();
        
        private bool _loadingFinished;
        
        public IPluginSource Source { get; } = source;

        public Task LoadingTask => _loadingCompletionSource.Task;

        public CancellationToken LoadingCancellationToken
        {
            get
            {
                CancellationToken ct;
                lock (_lifecycleLock)
                {
                    ct = _cancellationTokenSource.Token;
                }

                return ct;
            }
        }

        public bool HasBeenRemoved { get; set; }

        public HashSet<VersionedPluginId> LoadedPlugins { get; } = [];

        public void OnLoadingFinished()
        {
            lock (_lifecycleLock)
            {
                if (_loadingFinished)
                    return;

                _loadingFinished = true;
                _loadingCompletionSource.TrySetResult();
                _cancellationTokenSource.Dispose();
            }
        }
        
        public void CancelLoading()
        {
            lock (_lifecycleLock)
            {
                if (!_loadingFinished)
                    _cancellationTokenSource.Cancel();
            }
        }
    }
}