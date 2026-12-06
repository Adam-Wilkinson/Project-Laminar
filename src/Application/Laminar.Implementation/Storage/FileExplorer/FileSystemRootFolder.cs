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
    private const string InfoFileName = ".laminar.data";
    private readonly IFileSystem _fileSystem;
    private readonly IFileSystemMonitor _fileSystemMonitor;
    private readonly IFileSystemFolderDefinition _definition;
    // private readonly IDataOnDisk<IPersistentDictionary> _persistentDataOnDisk;
    
    // private FileSystemPath _path;
    private IDisposable _currentMonitor;
    private bool _isDisposed;

    public FileSystemRootFolder(
        IFileSystemFolderDefinition definition,
        IFileSystem fileSystem,
        IEncodableDataFactory dataFactory,
        IFileSystemMonitor monitor,
        IFileSystemGraph graph) 
        : base(definition.Data ?? dataFactory.GetEncodableData<IPersistentDictionary>(), fileSystem, graph)
    {
        _definition = definition;
        _fileSystem = fileSystem;
        _fileSystemMonitor = monitor;
        // _persistentDataOnDisk = persistentDataManager.GetDataOnDisk(path.ChildPath(InfoFileName), new JsonPersistentDataTranscoder(null!), persistentData);
        _currentMonitor = monitor.StartMonitoring(this);

        Refresh();
    }
    
    // public FileSystemRootFolder(
    //     FileSystemPath path, 
    //     IPersistentDictionary persistentData,
    //     IFileSystem fileSystem,
    //     IPersistentDataManager persistentDataManager,
    //     IFileSystemMonitor monitor,
    //     IFileSystemGraph graph) 
    //     : base(persistentData, fileSystem, graph)
    // {
    //     _path = path;
    //     _fileSystem = fileSystem;
    //     _fileSystemMonitor = monitor;
    //     _persistentDataOnDisk = persistentDataManager.GetDataOnDisk(path.ChildPath(InfoFileName), new JsonPersistentDataTranscoder(null!), persistentData);
    //     _currentMonitor = monitor.StartMonitoring(this, [ _persistentDataOnDisk.Location ]);
    //
    //     Refresh();
    // }

    public override FileSystemPath Path => _definition.Path;
    
    public override void SetNameInternal(FileSystemGraph.MutationToken _, string newNameWithExtension)
    {
        if (Path.NameAndExtension == newNameWithExtension) return;
        
        if (Path.Parent is not { } parentPath) 
            throw new InvalidOperationException();

        var newPath = parentPath.ChildPath(newNameWithExtension);

        if (_definition.OnRenamed(newPath) is not ModificationDecision.Proceed)
            return;
        
        Name.Value = newNameWithExtension;
        
        _currentMonitor.Dispose();
        _currentMonitor = _fileSystemMonitor.StartMonitoring(this);
        OnPropertyChanged(nameof(Path));
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _definition.Dispose();
        _currentMonitor.Dispose();
    }

    public IUserAction DeleteUserAction => _definition.DeleteAction;
}