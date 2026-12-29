using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Storage.FileExplorer.Notifications;

internal sealed class LoadingRequiredPluginNotification(VersionedPluginId plugin) 
    : INotificationHandle<INotification>
{
    public INotification Notification { get; } = new Notification<VersionedPluginId>
    {
        Severity = NotificationSeverity.Loading,
        Type = NotificationType.RuntimeLoadingPlugin,
        Data = plugin
    };
    
    public event EventHandler? NotificationResolved { add { } remove { } }
    
    public void Dispose()
    {
    }
}