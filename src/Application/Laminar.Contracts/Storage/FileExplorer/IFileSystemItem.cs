using System.ComponentModel;
using Laminar.Domain.Notifications;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Storage.FileExplorer;

/// <summary>
/// A representation of a storage item on the file system that is read-only,
/// which is modified by the <see cref="IFileBrowser"/>
/// </summary>
public interface IFileSystemItem : INotifyPropertyChanged
{
    public FileSystemPath Path { get; }

    public FileSystemItemType Info { get; }
    
    public IReadOnlyObservableValue<FileSystemItemStatus> Status { get; }
    
    public string UserFriendlyName { get; }

    public bool IsEnabled { get; set; }
    
    public bool IsEffectivelyEnabled { get; }
    
    public IFileSystemFolder? ParentFolder { get; }

    public NotificationManager NotificationManager { get; }
    
    public void Refresh();
}