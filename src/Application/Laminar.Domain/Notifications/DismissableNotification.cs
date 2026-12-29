namespace Laminar.Domain.Notifications;

public class DismissableNotification<TData>(Func<Task> dismiss) 
    : DismissableNotification(dismiss), IDismissableNotification<TData>, INotification<TData>
{
    public required TData Data { get; init; }
}

public class DismissableNotification(Func<Task> dismiss) : Notification, IDismissableNotification
{
    public Task Dismiss() => dismiss();
}

public interface IDismissableNotification<out TData> : IDismissableNotification
{
    public TData Data { get; }
}

public interface IDismissableNotification : INotification
{
    public Task Dismiss();
}

public interface INotificationHandle<out TNotification> : IDisposable where TNotification : INotification
{
    public TNotification Notification { get; }

    public event EventHandler? NotificationResolved;
}

public class Notification<TData> : Notification, INotification<TData>
{
    public required TData Data { get; init; }
}

public class Notification : INotification
{
    public required NotificationSeverity Severity { get; init; }
    public required NotificationType Type { get; init; }
}

public interface INotification<out TData> : INotification
{
    public TData Data { get; }
}

public interface INotification
{
    public NotificationSeverity Severity { get; }
    
    public NotificationType Type { get; }
}