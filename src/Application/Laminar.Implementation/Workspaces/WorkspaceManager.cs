using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.DataManagement;
using Laminar.Domain.Extensions;
using Laminar.Domain.Observables.Collections;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.Workspaces;

internal sealed class WorkspaceManager(
    IPersistentDataManager dataManager,
    IUserActionManager userActionManager,
    IFileSystem fileSystem,
    IServiceProvider serviceProvider) 
    : IWorkspaceManager, IDisposable
{
    private const string WorkspaceFileName = ".laminar.workspace";
    private static readonly FileSystemPath DefaultWorkspace = DataLocations.RoamingDataFolder.ChildPath("Default").ChildPath(WorkspaceFileName);
    
    private readonly Dictionary<FileSystemPath, IWorkspace> _workspaceDictionary = [];
    private readonly IPersistentValue<List<FileSystemPath>> _workspacePaths = dataManager
        .GetDataStore(DataStoreKey.PersistentData)
        ["Workspaces"].GetValueOrInitialize<List<FileSystemPath>>([DefaultWorkspace]);

    private IUserActionScope ActionScope => field ??= userActionManager
        .GetScope(IFileBrowser.ActionScopeKey)
        .AddContextDependency(new WorkspaceActionDependencies(this, _workspacePaths, fileSystem));
    
    private IDisposable? _workspacesSubscription; 

    public IReadOnlyObservableList<IWorkspace> Workspaces => field ??= CreateWorkspaces();

    public Task<UserActionResult> AddWorkspace(FileSystemPath workspacePath)
        => ActionScope.ExecuteAction(new CreateWorkspaceAction(workspacePath));

    public Task<UserActionResult> RemoveWorkspace(FileSystemPath workspacePath)
        => ActionScope.ExecuteAction(new RemoveWorkspaceAction(workspacePath));

    public IWorkspace? TryGetWorkspace(FileSystemPath workspacePath)
        => _workspaceDictionary.TryGetValue(workspacePath, out var workspace) ? workspace : null;

    public event PluginChangedEventHandler? PluginChanged;

    public void Dispose()
    {
        _workspacesSubscription?.Dispose();
    }
    
    private IReadOnlyObservableList<IWorkspace> CreateWorkspaces()
    {
        var workspaces = _workspacePaths.ToObservableList()
            .ObservableMap(IWorkspace (x) => ActivatorUtilities.CreateInstance<Workspace>(serviceProvider, x));
        _workspacesSubscription = workspaces.SubscribeForEach(OnWorkspaceAdded, OnWorkspaceRemoved);
        return workspaces;
    }

    private void PluginManagerOnPluginChanged(object? sender, PluginChangedEventArgs e) 
        => PluginChanged?.Invoke(this, e);
    
    private void OnWorkspaceAdded(IWorkspace workspace)
    {
        _workspaceDictionary[workspace.RootFolder.Path] = workspace;
        workspace.PluginManager.InstalledPlugins.Changed += PluginManagerOnPluginChanged;
        foreach (var plugin in workspace.PluginManager.InstalledPlugins)
        {
            PluginChanged?.Invoke(this, new PluginChangedEventArgs
            {
                ChangedWorkspace = workspace,
                ChangeType = PluginChangedType.Added,
                PluginId = plugin
            });
        }
    }

    private void OnWorkspaceRemoved(IWorkspace workspace)
    {
        _workspaceDictionary.Remove(workspace.RootFolder.Path);
        workspace.PluginManager.InstalledPlugins.Changed -= PluginManagerOnPluginChanged;
        foreach (var plugin in workspace.PluginManager.InstalledPlugins)
        {
            PluginChanged?.Invoke(this, new PluginChangedEventArgs
            {
                ChangedWorkspace = workspace,
                ChangeType = PluginChangedType.Removed,
                PluginId = plugin
            });
        }
        (workspace as IDisposable)?.Dispose();
    }
}