using System.ComponentModel;
using System.Runtime.CompilerServices;
using Laminar.Domain.Observables.Collections;

namespace Laminar.Domain.Notifications;

public sealed class NotificationManager : INotifyPropertyChanged
{
    private readonly ObservableList<RegisteredNotification> _allNotifications = [];
    
    public event PropertyChangedEventHandler? PropertyChanged;

    public NotificationSeverity MaximumSeverity 
    { 
        get;
        private set => SetField(ref field, value);
    } = NotificationSeverity.None;

    public IReadOnlyObservableList<INotification> AllNotifications =>
        _allNotifications.ObservableMap(x => x.NotificationHandle.Notification);

    public IDisposable AddNotification(INotificationHandle<INotification> notification)
    {
        var newNotification = new RegisteredNotification(notification, this);
        _allNotifications.Add(newNotification);
        OnSeverityAdded(notification.Notification.Severity);
        return newNotification;
    }

    private void RemoveNotification(RegisteredNotification notification)
    {
        _allNotifications.Remove(notification);
        OnSeverityRemoved(notification.NotificationHandle.Notification.Severity);
    }
    
    private void OnSeverityAdded(NotificationSeverity severity)
    {
        MaximumSeverity = (NotificationSeverity)Math.Max((int)MaximumSeverity, (int)severity);
    }

    private void OnSeverityRemoved(NotificationSeverity severity)
    {
        if (severity == MaximumSeverity)
        {
            MaximumSeverity = AllNotifications.Count == 0
                ? NotificationSeverity.None
                : (NotificationSeverity)AllNotifications.Max(x => (int)x.Severity);
        }
    }
    
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    private class RegisteredNotification : IDisposable
    {
        private readonly NotificationManager _manager;
        private bool _isDisposed;
        
        public RegisteredNotification(INotificationHandle<INotification> notification, NotificationManager manager)
        {
            _manager = manager;
            NotificationHandle = notification;
            notification.NotificationResolved += OnNotificationResolved;
        }

        public INotificationHandle<INotification> NotificationHandle { get; }

        private void OnNotificationResolved(object? sender, EventArgs e)
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _manager.RemoveNotification(this);
            NotificationHandle.NotificationResolved -= OnNotificationResolved;
        }
    }
}