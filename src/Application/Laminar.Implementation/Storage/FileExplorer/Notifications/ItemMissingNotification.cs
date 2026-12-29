using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Domain.Notifications;
using Laminar.Domain.Notifications.Resolutions;
using Laminar.Domain.Observables.Value;

namespace Laminar.Implementation.Storage.FileExplorer.Notifications;

internal sealed class ItemMissingNotification 
    : INotificationHandle<IResolvableNotification<StorageItemMissingResolution>>
{
    private readonly IFileSystemItem _item;
    private readonly IFileSystemGraph _graph;

    public ItemMissingNotification(IFileSystemItem item, IFileSystemGraph graph)
    {
        _item = item;
        _graph = graph;
        item.Status.Changed += StatusOnChanged;
    }

    public IResolvableNotification<StorageItemMissingResolution> Notification => field ??=
        new ResolvableNotification<StorageItemMissingResolution>(Resolve)
        {
            Severity = NotificationSeverity.Error,
            Type = NotificationType.StorageItemMissing,
        };

    public event EventHandler? NotificationResolved;

    private Task Resolve(StorageItemMissingResolution parameter)
    {
        switch (parameter)
        {
            case StorageItemMissingResolution.RemoveFolder:
                _graph.Remove(_item);
                break;
            case StorageItemMissingResolution.PointToNewFolder:
                throw new NotImplementedException();
            default:
                throw new ArgumentOutOfRangeException(nameof(parameter), parameter, null);
        }
        
        NotificationResolved?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void StatusOnChanged(object? sender, ObservableValueChangedEventArgs<FileSystemItemStatus> e)
    {
        if (e.NewValue == FileSystemItemStatus.Ok)
        {
            NotificationResolved?.Invoke(this, EventArgs.Empty);
        }
    }
    
    public void Dispose()
    {
        _item.Status.Changed -= StatusOnChanged;
    }
}