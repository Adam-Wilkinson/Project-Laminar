using Laminar.Domain.ValueObjects;

namespace Laminar.Domain.Notifications;

public sealed class NotificationManager : IDisposable
{
    private readonly Notifications _notificationCollection = [];
    private readonly CompositeDisposable _disposables = [];
    
    public INotifications Notifications => _notificationCollection;

    public void AddChild(INotifications notifications) => _disposables.Add(Notifications.AddChild(notifications));

    public IDisposable AddNotification(INotificationHandle<INotification> notification)
    {
        _notificationCollection.Add(notification.Notification);
        var registration = new RegisteredNotification(notification, this);
        _disposables.Add(registration);
        return registration;
    }

    private void RemoveNotification(RegisteredNotification notification)
    {
        _disposables.Remove(notification);
        _notificationCollection.Remove(notification.Handle.Notification);
    }
    
    public void Dispose() => _disposables.Dispose();

    private class RegisteredNotification : IDisposable
    {
        private readonly NotificationManager _manager;
        private bool _isDisposed;
        private bool _handleDisposed;
        
        public RegisteredNotification(INotificationHandle<INotification> notification, NotificationManager manager)
        {
            _manager = manager;
            Handle = notification;
            notification.NotificationResolved += OnNotificationResolved;
        }

        public INotificationHandle<INotification> Handle { get; }

        private void OnNotificationResolved(object? sender, EventArgs e)
        {
            _handleDisposed = true;
            Dispose();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _manager.RemoveNotification(this);
            Handle.NotificationResolved -= OnNotificationResolved;
            if (_handleDisposed) return;
            _handleDisposed = true;
            Handle.Dispose();
        }
    }
}