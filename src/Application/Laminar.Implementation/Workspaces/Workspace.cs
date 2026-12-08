using System.ComponentModel;
using System.Runtime.CompilerServices;
using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Scripting;
using Laminar.Implementation.Scripting.NodeWrapping;
using Laminar.Implementation.Storage.FileExplorer.Notifications;
using Laminar.Implementation.Storage.PersistentData;
using Laminar.Implementation.Workspaces.PluginLoading;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.Workspaces;

internal sealed class Workspace : IWorkspace, INotifyPropertyChanged, IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IDataOnDisk<IPersistentDictionary> _persistentData;
    private readonly IExceptionHandler _exceptionHandler;
    private readonly IRootFolderHandle _rootFolderHandle;
    
    private bool _isDisposed;
    
    public Workspace(
        FileSystemPath workspaceFilePath,
        IFileSystemGraph graph,
        IFileSystem fileSystem,
        IPersistentDataManager persistentDataManager,
        IExceptionHandler exceptionHandler,
        IUserActionManager userActionManager,
        IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _exceptionHandler = exceptionHandler;
        ActionScope = userActionManager.GetScope(Random.Shared.Next().ToString());
        if (workspaceFilePath.Parent is not { } rootFolderPath) 
            throw new InvalidOperationException("Workspace file does not have a parent");

        if (!fileSystem.Exists(rootFolderPath))
        {
            fileSystem.CreateDirectory(rootFolderPath);
        }
        
        _persistentData = persistentDataManager.GetDataOnDisk<IPersistentDictionary>(workspaceFilePath,
                new JsonPersistentDataTranscoder(null!));
        
        _rootFolderHandle = graph.CreateRootFolder(
            new WorkspaceRootFolderDefinition(rootFolderPath,
            _persistentData.Data["FileSystemState"].GetOrCreateCollection<IPersistentDictionary>(),
            OnFolderRenamed));

        Name = RootFolder.UserFriendlyName;
        _ = RunBackgroundStartup();
    }

    public string Name { get; private set => SetField(ref field, value); }
    
    public IPluginManager PluginManager => field ??= ActivatorUtilities.CreateInstance<PluginManager>(_serviceProvider, this); 
    
    public IScriptingFactory ScriptingFactory => field ??= ActivatorUtilities.CreateInstance<ScriptingFactory>(_serviceProvider, this); 
    
    public ILoadedNodeManager NodeManager => field ??= ActivatorUtilities.CreateInstance<LoadedNodeManager>(_serviceProvider, this);

    public IUserActionScope ActionScope { get; }

    public IFileSystemFolder RootFolder => _rootFolderHandle.Folder;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _rootFolderHandle.Dispose();
        _persistentData.Dispose();
    }
    
    private async Task RunBackgroundStartup()
    {
        foreach (var pluginData in _persistentData.Data["required-plugins"].GetOrCreateCollection<IPersistentList>())
        {
            try
            {
                await InstallPluginFromData(pluginData);
            }
            catch (Exception ex)
            {
                await _exceptionHandler.OnExceptionAsync(ex);
            }
        }
    }

    private async Task InstallPluginFromData(IPersistentDataPoint requiredPlugin)
    {
        var pluginInfo = requiredPlugin.GetOrCreateCollection<IPersistentDictionary>();
        if (!pluginInfo["id"].GetValue<string>().TryGetResult(out var pluginId, out var idError))
        {
            await _exceptionHandler.OnExceptionAsync(new Exception("Unable to get plugin id", idError));
            return;
        }
        
        if (!pluginInfo["version"].GetValue<SemanticVersion>().TryGetResult(out var version, out var versionError))
        {
            await _exceptionHandler.OnExceptionAsync(new Exception("Unable to get plugin version", versionError));
            return;
        }
        
        var versionedPluginId = new VersionedPluginId(pluginId.Value, version.Value); 
        bool loadedPlugin;
        using (var _ = RootFolder.NotificationManager.AddNotification(new LoadingRequiredPluginNotification(versionedPluginId)))
        {
            loadedPlugin = await PluginManager.EnsurePluginInstalled(versionedPluginId);
        }
        
        if (!loadedPlugin)
        {
            RootFolder.NotificationManager.AddNotification(new PluginNotFoundNotification(versionedPluginId));
        }
    }

    private ModificationDecision OnFolderRenamed(FileSystemPath newPath)
    {
        Name = newPath.NameAndExtension;
        return ModificationDecision.Proceed;
    }
}