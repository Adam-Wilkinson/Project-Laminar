using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Storage.FileExplorer.Graph;

public interface IFileSystemItemFactory
{
    public const string PersistenceNameKey = "Name";
    public const string PersistenceIsFolderKey = "IsFolder";
    
    public IFileSystemFile CreateFile(IFileSystemFolder parent, string nameAndExtension);
    
    public IFileSystemFolder CreateFolder(IFileSystemFolder parent, string name);
    
    public RootFolderHandle CreateRootFolder(IFileSystemFolderDefinition definition);
    
    public IFileSystemItem CreateFromPersistentData(IFileSystemFolder parent, IPersistentDictionary persistentDictionary);
}

public record RootFolderHandle(IFileSystemFolder Folder, IFileSystemFolderDefinition Definition, IDisposable Disposable);