using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Storage.FileExplorer.Notifications;

internal sealed class PluginNotFoundNotification(VersionedPluginId pluginId) 
    : INotificationHandle<DismissableNotification<VersionedPluginId>>
{
    public DismissableNotification<VersionedPluginId> Notification => field ??= new (OnDismissed)
    {
        Severity = NotificationSeverity.Warning,
        Type = NotificationType.RuntimePluginNotFound,
        Data = pluginId
    };
    
    public event EventHandler? NotificationResolved;
    
    private Task OnDismissed()
    {
        NotificationResolved?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }
}