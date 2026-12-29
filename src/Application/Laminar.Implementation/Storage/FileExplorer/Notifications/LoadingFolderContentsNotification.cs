using Laminar.Domain.Notifications;

namespace Laminar.Implementation.Storage.FileExplorer.Notifications;

internal sealed class LoadingFolderContentsNotification 
    : INotificationHandle<INotification>
{
    public INotification Notification { get; } = new Notification
    {
        Severity = NotificationSeverity.Loading,
        Type = NotificationType.LoadingFolderContents,
    };
    
    public event EventHandler? NotificationResolved { add { } remove { } }
    
    public void Dispose()
    {
    }
}