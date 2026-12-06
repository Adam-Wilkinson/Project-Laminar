using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Scripting.NodeWrapping;
using Laminar.Implementation.Scripting.UserActions;

namespace Laminar.Implementation.Scripting.Notifications;

internal sealed class PluginDoesNotContainNodeNotification(NodeContainer nodeContainer, VersionedPluginId plugin) 
    : INotificationHandle<DismissableNotification<VersionedPluginId>>
{
    public DismissableNotification<VersionedPluginId> Notification => field ??=
        new DismissableNotification<VersionedPluginId>(Dismiss)
        {
            Severity = NotificationSeverity.Error,
            Type = NotificationType.PluginDoesNotContainNode,
            Data = plugin
        };
    
    public event EventHandler? NotificationResolved;

    private async Task Dismiss()
    {
        if (nodeContainer.Host is not { } context) return;

        var deleteResult =
            await context.HostScript.ActionScope.ExecuteAction(new DeleteNodeAction(nodeContainer, context.Nodes)); 
        
        if (deleteResult.Succeeded)
        {
            NotificationResolved?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {        
    }
}