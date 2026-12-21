using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Extensions;
using Laminar.Implementation.Storage.FileExplorer.Notifications;
using Laminar.Implementation.Workspaces.PluginLoading.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginManager : IPluginManager
{
    private readonly WritableInstalledPluginCollection _userInstalledPlugins;
    private readonly IPersistentList _persistentData;
    private readonly IExceptionHandler _exceptionHandler;
    private readonly IUserActionScope _actionScope;
    private readonly IEncodableDataFactory _dataFactory;
    private readonly IPluginLibrary _pluginLibrary;
    private readonly IServiceProvider _serviceProvider;
    
    private readonly NotificationManager _notificationManager = new();
    private readonly IWorkspace _host;
    
    public PluginManager(
        IWorkspace host, 
        IPersistentList persistentData, 
        IPluginLibrary library, 
        IEncodableDataFactory dataFactory, 
        IExceptionHandler exceptionHandler,
        IServiceProvider serviceProvider)
    {
        _persistentData = persistentData;
        _exceptionHandler = exceptionHandler;
        _pluginLibrary = library;
        _host = host;
        _dataFactory = dataFactory;
        _serviceProvider = serviceProvider;
        
        _userInstalledPlugins = new WritableInstalledPluginCollection(host, exceptionHandler);
        _actionScope = host.ActionScope.AddContextDependency(new PluginActionDependencies(host, library, _userInstalledPlugins));
        StartupTask = Startup();
    }

    public Task StartupTask { get; }

    public INotifications Notifications => _notificationManager.Notifications;
    
    public IInstalledPluginCollection InstalledPlugins => _userInstalledPlugins;
    
    public IPluginModificationScope CreatePluginModificationScope() =>
        ActivatorUtilities.CreateInstance<PluginModificationScope>(_serviceProvider, _host, _userInstalledPlugins);
    
    public async Task<UserActionResult> EnsurePluginInstalled(VersionedPluginId pluginId)
    {
        await StartupTask;
        var result = await _actionScope.ExecuteAction(new InstallPluginAction(pluginId));
        if (result.Succeeded)
        {
            _persistentData.Clear();
            foreach (var plugin in InstalledPlugins.GetVersionedPlugins())
            {
                _persistentData.AddNext().GetOrCreateCollection(plugin.CreatePluginData(_dataFactory));
            }
        }
        
        return result;
    }

    public async Task<UserActionResult> UninstallPlugin(string pluginId)
    {
        await StartupTask;
        var result = await _actionScope.ExecuteAction(new UninstallPluginAction(pluginId));
        if (result.Succeeded)
        {
            _persistentData.Clear();
            foreach (var plugin in InstalledPlugins.GetVersionedPlugins())
            {
                _persistentData.AddNext().GetOrCreateCollection(plugin.CreatePluginData(_dataFactory));
            }
        }

        return result;
    }
    
    
    private async Task Startup()
    {
        using var modificationScope = CreatePluginModificationScope();
        foreach (var pluginData in _persistentData)
        {
            try
            {
                await InitializePluginFromData(pluginData, modificationScope.ModificationContext);
            }
            catch (Exception ex)
            {
                await _exceptionHandler.OnExceptionAsync(ex);
            }
        }
    }

    private async Task InitializePluginFromData(IPersistentDataPoint data, IPluginModificationContext context)
    {
        if (!VersionedPluginId.ReadPluginData(data).TryGetResult(out var plugin, out var dataReadException))
        {
            await _exceptionHandler.OnExceptionAsync(dataReadException);
            return;
        }

        using var loadingNotification = _notificationManager.AddNotification(new LoadingRequiredPluginNotification(plugin));
        if (await _pluginLibrary.GetPluginSourceOrNull(plugin) is not { } pluginSource)
        {
            _notificationManager.AddNotification(new PluginNotFoundNotification(plugin));
            return;
        }

        if (!(await pluginSource.InstallPlugin(plugin, context)).TryGetResult(out var newPlugin, out var installException))
        {
            await _exceptionHandler.OnExceptionAsync(installException);
            return;
        }
        
        _userInstalledPlugins.Add(newPlugin);
    }
}