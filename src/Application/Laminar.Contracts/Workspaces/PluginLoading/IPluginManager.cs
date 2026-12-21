using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface IPluginManager
{
    public Task StartupTask { get; }

    public INotifications Notifications { get; }

    public IPluginModificationScope CreatePluginModificationScope();
    
    public IInstalledPluginCollection InstalledPlugins { get; }
    
    public Task<UserActionResult> EnsurePluginInstalled(VersionedPluginId pluginId);
    
    public Task<UserActionResult> UninstallPlugin(string pluginId);
}