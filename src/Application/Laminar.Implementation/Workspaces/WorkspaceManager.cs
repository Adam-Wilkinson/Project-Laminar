using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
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
    IServiceProvider serviceProvider) 
    : IWorkspaceManager, IDisposable
{
    private const string WorkspaceFileName = ".laminar.workspace";
    private static readonly FileSystemPath DefaultWorkspace = DataLocations.RoamingDataFolder.ChildPath("Default").ChildPath(WorkspaceFileName);

    private readonly IPersistentValue<List<FileSystemPath>> _workspacePaths = dataManager
        .GetDataStore(DataStoreKey.PersistentData)
        ["Workspaces"].GetValueOrInitialize<List<FileSystemPath>>([DefaultWorkspace]);
    
    private IDisposable? _workspacesSubscription; 

    public IReadOnlyObservableList<IWorkspace> Workspaces => field ??= CreateWorkspaces();

    public Task<UserActionResult> AddWorkspace(FileSystemPath workspacePath)
        => userActionManager.GetScope(IFileBrowser.ActionScopeKey).ExecuteAction(new CreateWorkspaceAction(_workspacePaths, workspacePath));

    public Task<UserActionResult> RemoveWorkspace(FileSystemPath workspacePath)
        => userActionManager.GetScope(IFileBrowser.ActionScopeKey).ExecuteAction(new RemoveWorkspaceAction(_workspacePaths, workspacePath));
    
    private void PluginManagerOnPluginChanged(object? sender, PluginChangedEventArgs e)
    {
        PluginChanged?.Invoke(sender, e);
    }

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

    private void OnWorkspaceAdded(IWorkspace workspace)
    {
        workspace.PluginManager.InstalledPlugins.Changed += PluginManagerOnPluginChanged;
    }

    private void OnWorkspaceRemoved(IWorkspace workspace)
    {
        workspace.PluginManager.InstalledPlugins.Changed -= PluginManagerOnPluginChanged;
        (workspace as IDisposable)?.Dispose();
    }
}