using System.ComponentModel;
using System.Runtime.CompilerServices;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.Notifications;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Storage.FileExplorer.Graph;
using Laminar.Implementation.Storage.FileExplorer.Notifications;

namespace Laminar.Implementation.Storage.FileExplorer;

internal abstract class FileSystemItem : IMutableFileSystemItem
{
    private readonly IFileSystem _fileSystem;
    private readonly IFileSystemGraph _graph;
    private readonly IPersistentValue<bool> _isEnabled;
    private readonly ObservableValue<FileSystemItemStatus> _effectiveStatus = new(FileSystemItemStatus.Ok);
    
    private FileSystemItemStatus _status = FileSystemItemStatus.Ok;
    private IDisposable? _itemMissingNotification;
    
    protected FileSystemItem(IPersistentDictionary persistentData, IFileSystem fileSystem, IFileSystemGraph graph)
    {
        _fileSystem = fileSystem;
        _graph = graph;
        PersistentStorage = persistentData;

        var nameDataPoint = PersistentStorage[IFileSystemItemFactory.PersistenceNameKey];
        
        Name = nameDataPoint.GetValue<string>()
            .TryGetResult(out var result, out var error)
            ? result
            : throw new InvalidOperationException("Unable to get name of storage item", error);
        _isEnabled = PersistentStorage[nameof(IsEnabled)].GetValueOrInitialize(true);
    }

    internal IPersistentDictionary PersistentStorage { get; }
    
    protected IPersistentValue<string> Name { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public virtual FileSystemPath Path => ParentFolder is not null
        ? ComputePathFromParent(ParentFolder)
        : throw new InvalidOperationException("Non-root storage items must have a parent");

    public abstract FileSystemItemType Info { get; }

    public IReadOnlyObservableValue<FileSystemItemStatus> Status => _effectiveStatus;

    public string UserFriendlyName
    {
        get
        {
            var possible = _fileSystem.GetNameWithoutExtension(Path);
            return string.IsNullOrWhiteSpace(possible) ? Path.NameAndExtension : possible;
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled.Value;
        set
        {
            if (value == _isEnabled.Value) return;
            _isEnabled.Value = value;
            OnPropertyChanged();
            OnEffectivelyEnabledChanged();
        }
    }

    public virtual bool IsEffectivelyEnabled => IsEnabled && (ParentFolder is null || ParentFolder.IsEffectivelyEnabled);

    protected NotificationManager NotificationManager { get; } = new();

    public INotifications Notifications => NotificationManager.Notifications;
    
    public IFileSystemFolder? ParentFolder { get; private set; }
    
    public void Refresh()
    {
        if (!_fileSystem.Exists(Path))
        {
            SetStatus(_status | FileSystemItemStatus.ItemMissing);
            _itemMissingNotification = NotificationManager.AddNotification(new ItemMissingNotification(this, _graph));
        }
        else
        {
            SetStatus(_status & ~FileSystemItemStatus.ItemMissing);
            _itemMissingNotification?.Dispose();
        }
        
        RefreshOverride();
    }
    
    public virtual void SetNameInternal(FileSystemGraph.MutationToken _, string newNameWithExtension)
    {
        if (newNameWithExtension == Name.Value) return;
        Name.Value = newNameWithExtension;
        OnPropertyChanged(nameof(Path));
        OnPropertyChanged(nameof(UserFriendlyName));
    }

    public void SetParentInternal(FileSystemGraph.MutationToken _, IFileSystemFolder newParent) => SetParent(newParent);
    
    public void SetStatusInternal(FileSystemGraph.MutationToken _, FileSystemItemStatus newStatus) => SetStatus(newStatus);
    
    protected virtual void SetStatus(FileSystemItemStatus newStatus)
    {
        _status = newStatus;
        var newEffectiveStatus = ParentFolder is null ? _status : _status | newStatus;
        if (_effectiveStatus.Value == newEffectiveStatus) return;
        _effectiveStatus.Value = newEffectiveStatus;
        OnStatusChanged(newEffectiveStatus);
    }

    protected virtual void OnStatusChanged(FileSystemItemStatus newStatus)
    {
        
    }

    internal void OnParentStatusChanged(FileSystemItemStatus newStatus) => _effectiveStatus.Value = _status | newStatus;
    
    internal virtual void OnEffectivelyEnabledChanged()
    {
        OnPropertyChanged(nameof(IsEffectivelyEnabled));
    }
    
    protected void SetParent(IFileSystemFolder newParent)
    {
        if (ParentFolder == newParent)
            return;
        
        ParentFolder = newParent;
        OnPropertyChanged(nameof(Path));
    }
    
    protected FileSystemPath ComputePathFromParent(IFileSystemFolder parent) => parent.Path.ChildPath(Name.Value);

    protected virtual void RefreshOverride()
    {
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<TField>(ref TField field, TField value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<TField>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}