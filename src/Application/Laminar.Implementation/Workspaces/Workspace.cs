using System.ComponentModel;
using System.Runtime.CompilerServices;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Scripting;
using Laminar.Implementation.Scripting.NodeWrapping;
using Laminar.Implementation.Storage.PersistentData;
using Laminar.Implementation.Workspaces.PluginLoading;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.Workspaces;

internal sealed class Workspace : IWorkspace, INotifyPropertyChanged, IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IDataOnDisk<IPersistentDictionary> _persistentData;
    private readonly IRootFolderHandle _rootFolderHandle;
    private readonly NotificationManager _notificationManager = new();
    
    private bool _isDisposed;
    
    public Workspace(
        FileSystemPath workspaceFilePath,
        IFileSystemGraph graph,
        IFileSystem fileSystem,
        IPersistentDataManager persistentDataManager,
        IUserActionManager userActionManager,
        IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        ActionScope = userActionManager.GetScope(Random.Shared.Next().ToString());
        if (workspaceFilePath.Parent is not { } rootFolderPath) 
            throw new InvalidOperationException("Workspace file does not have a parent folder");

        if (!fileSystem.Exists(rootFolderPath))
        {
            fileSystem.CreateDirectory(rootFolderPath);
        }
        
        _persistentData = persistentDataManager.GetDataOnDisk<IPersistentDictionary>(workspaceFilePath,
                new JsonPersistentDataTranscoder(null!));
        
        _rootFolderHandle = graph.CreateRootFolder(
            new WorkspaceRootFolderDefinition(rootFolderPath,
            _persistentData.Data["FileSystemState"].GetOrCreateCollection<IPersistentDictionary>(),
            _notificationManager.Notifications,
            OnFolderRenamed));

        Name = RootFolder.UserFriendlyName;
        PluginManager = ActivatorUtilities.CreateInstance<PluginManager>(serviceProvider, this,
            _persistentData.Data["required-plugins"].GetOrCreateCollection<IPersistentList>());
        _notificationManager.AddChild(PluginManager.Notifications);
    }

    public string Name { get; private set => SetField(ref field, value); }

    public IPluginManager PluginManager { get; }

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
        _notificationManager.Dispose();
    }

    private ModificationDecision OnFolderRenamed(FileSystemPath newPath)
    {
        Name = newPath.NameAndExtension;
        return ModificationDecision.Proceed;
    }
}