using System.ComponentModel;
using System.Runtime.CompilerServices;
using Laminar.Domain.Observables.Collections;

namespace Laminar.Domain.Notifications;

internal sealed class Notifications : ReadOnlyObservableListBase<INotification>, INotifications
{
    private readonly ObservableList<INotification> _allNotifications = [];

    public NotificationSeverity MaximumSeverity
    {
        get;
        private set => SetField(ref field, value);
    } = NotificationSeverity.None;

    public override INotification this[int index] => _allNotifications[index];

    public override int Count => _allNotifications.Count;
    
    public event PropertyChangedEventHandler? PropertyChanged;
    
    public void Add(INotification notification)
    {
        _allNotifications.Add(notification);
        MaximumSeverity = (NotificationSeverity)Math.Max((int)MaximumSeverity, (int)notification.Severity); 
    }

    public void Remove(INotification notification)
    {
        _allNotifications.Remove(notification);
        if (notification.Severity == MaximumSeverity)
        {
            MaximumSeverity = Count == 0
                ? NotificationSeverity.None
                : (NotificationSeverity)_allNotifications.Max(x => (int)x.Severity);
        }
    }
    
    public IDisposable AddChild(INotifications child) => child.SubscribeForEach(Add, Remove);

    public override bool Contains(INotification value) => _allNotifications.Contains(value);

    public override int IndexOf(INotification value) => _allNotifications.IndexOf(value);

    public override IEnumerator<INotification> GetEnumerator() => _allNotifications.GetEnumerator();

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}