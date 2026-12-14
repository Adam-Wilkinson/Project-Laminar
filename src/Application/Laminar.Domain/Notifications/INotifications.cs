using System.ComponentModel;
using Laminar.Domain.Observables.Collections;

namespace Laminar.Domain.Notifications;

public interface INotifications : IReadOnlyObservableList<INotification>, INotifyPropertyChanged
{
    public NotificationSeverity MaximumSeverity { get; }

    public IDisposable AddChild(INotifications child);
}