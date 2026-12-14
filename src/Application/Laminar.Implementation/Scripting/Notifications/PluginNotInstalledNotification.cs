using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.Notifications;
using Laminar.Domain.Notifications.Resolutions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Scripting.NodeWrapping;
using Laminar.Implementation.Scripting.UserActions;

namespace Laminar.Implementation.Scripting.Notifications;

internal sealed class PluginNotInstalledNotification 
    : INotificationHandle<ResolvableNotification<VersionedPluginId, NodePluginNotInstalledResolution>>
{
    private readonly NodeContainer _nodeContainer;
    private readonly IPluginManager _pluginManager;
    private readonly VersionedPluginId _plugin;

    public PluginNotInstalledNotification(NodeContainer nodeContainer, VersionedPluginId plugin, IPluginManager pluginManager)
    {
        _nodeContainer = nodeContainer;
        _plugin = plugin;
        _pluginManager = pluginManager;
        _pluginManager.InstalledPlugins.ItemAdded += OnPluginAdded;
    }

    public ResolvableNotification<VersionedPluginId, NodePluginNotInstalledResolution> Notification => field ??=
        new ResolvableNotification<VersionedPluginId, NodePluginNotInstalledResolution>(Resolve)
        {
            Severity = NotificationSeverity.Error,
            Type = NotificationType.NodeSourcePluginMissing,
            Data = _plugin,
        };
    
    public event EventHandler? NotificationResolved;

    private async Task Resolve(NodePluginNotInstalledResolution parameter)
    {
        if (_nodeContainer.Host is not { } context) throw new InvalidOperationException("Cannot delete node without a host");
        
        if (!context.HostScript.NodeGraph.TryGetNodeKey(_nodeContainer, out var key)) throw new InvalidOperationException("Cannot delete node that is not present in node graph");
        
        switch (parameter)
        {
            case NodePluginNotInstalledResolution.DeleteNode:
                await context.HostScript.ActionScope.ExecuteAction(new DeleteNodeAction(key));
                break;
            case NodePluginNotInstalledResolution.InstallPlugin:
                await context.HostScript.Host.PluginManager.EnsurePluginInstalled(_plugin);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(parameter), parameter, null);
        }
        
        NotificationResolved?.Invoke(this, EventArgs.Empty);
    }

    private void OnPluginAdded(object? sender, string plugin)
    {
        if (_pluginManager.InstalledPlugins.GetPluginVersion(_plugin.Name) == _plugin.Version)
        {
            NotificationResolved?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        _pluginManager.InstalledPlugins.ItemAdded -= OnPluginAdded;
    }
}