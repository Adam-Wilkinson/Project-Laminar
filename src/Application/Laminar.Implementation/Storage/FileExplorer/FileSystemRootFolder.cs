using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.FileExplorer.Synchronization;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Storage.FileExplorer.Graph;

namespace Laminar.Implementation.Storage.FileExplorer;

internal class FileSystemRootFolder : FileSystemFolder, IDeleteActionOverride, IDisposable
{
    private readonly IFileSystemMonitor _fileSystemMonitor;
    private readonly IFileSystemFolderDefinition _definition;
    
    private IDisposable? _currentMonitor;
    private bool _isDisposed;

    public FileSystemRootFolder(
        IFileSystemFolderDefinition definition,
        IPersistentDictionary persistentData,
        IFileSystem fileSystem,
        IFileSystemMonitor monitor,
        IFileSystemGraph graph) 
        : base(persistentData, fileSystem, graph)
    {
        _definition = definition;
        _fileSystemMonitor = monitor;

        if (definition.InitializationFlags.HasFlag(InitializationFlags.CreateIfMissing) && !fileSystem.Exists(_definition.Path))
        {
            fileSystem.CreateDirectory(_definition.Path);
        }
        
        if (definition.DefaultStatus != FileSystemItemStatus.ItemMissing)
        {
            _currentMonitor = monitor.StartMonitoring(this);
        }
        
        if (definition.AdditionalNotifications is { } additionalNotifications)
        {
            NotificationManager.AddChild(additionalNotifications);
        }
        
        Refresh();
    }

    public override FileSystemPath Path => _definition.Path;

    protected override void OnStatusChanged(FileSystemItemStatus newStatus)
    {
        base.OnStatusChanged(newStatus);
        if (newStatus == FileSystemItemStatus.ItemMissing)
        {
            _currentMonitor?.Dispose();
            _currentMonitor = null;
        }
        else if (_currentMonitor is null)
        {
            _currentMonitor = _fileSystemMonitor.StartMonitoring(this);
        }
    }

    public override void SetNameInternal(FileSystemGraph.MutationToken _, string newNameWithExtension)
    {
        if (Path.NameAndExtension == newNameWithExtension) return;
        
        if (Path.Parent is not { } parentPath) 
            throw new InvalidOperationException();

        var newPath = parentPath.ChildPath(newNameWithExtension);

        if (_definition.OnRenamed(newPath) is not ModificationDecision.Proceed)
            return;
        
        Name.Value = newNameWithExtension;

        if (_currentMonitor is not null)
        {
            _currentMonitor?.Dispose();
            _currentMonitor = _fileSystemMonitor.StartMonitoring(this);   
        }
        
        OnPropertyChanged(nameof(Path));
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _currentMonitor?.Dispose();
        _currentMonitor = null;
    }

    public IUserAction DeleteUserAction => _definition.DeleteAction;
}