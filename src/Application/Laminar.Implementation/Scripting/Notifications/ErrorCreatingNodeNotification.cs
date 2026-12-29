using Laminar.Domain.Notifications;

namespace Laminar.Implementation.Scripting.Notifications;

internal sealed class ErrorCreatingNodeNotification(string nodeName) 
    : INotificationHandle<INotification<string>>
{
    public INotification<string> Notification { get; } = new Notification<string>
    {
        Severity = NotificationSeverity.Error,
        Type = NotificationType.ErrorCreatingNode,
        Data = nodeName
    };
    
    public event EventHandler? NotificationResolved { add { } remove { } }
    
    public void Dispose()
    {
    }
}