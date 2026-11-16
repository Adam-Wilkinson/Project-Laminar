using System.Diagnostics;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Storage.FileExplorer.Graph;

internal sealed class FileSystemGraph(
    IMutableFileSystemItemRepository repository,
    IFileSystemItemFactory itemFactory,
    IEncodableDataFactory dataFactory) : IFileSystemGraph, IDisposable
{
    private static MutationToken _token = null!;
    private readonly Dictionary<FileSystemPath, IFileSystemRootFolder> _rootFolders = [];
    
    public IFileSystemRootFolder CreateRootFolder(FileSystemPath path, IPersistentDictionary? data = null)
    {
        if (_rootFolders.ContainsKey(path))
        {
            throw new InvalidOperationException("Root folder already registered");
        }
        
        data ??= dataFactory.GetEncodableData<IPersistentDictionary>();
        var newRoot = itemFactory.CreateRootFolder(path, data);
        _rootFolders.Add(path, newRoot);
        repository.Add(_token, newRoot);
        return newRoot;
    }

    public bool ReleaseRootFolder(FileSystemPath folderPath, RemoveRootFolderBehaviors behaviors = RemoveRootFolderBehaviors.None)
    {
        if (!_rootFolders.Remove(folderPath, out var rootFolder))
        {
            return false;
        }

        ToMutable(rootFolder).OnRemoved(_token, behaviors);
        repository.Remove(_token, rootFolder);
        return true;
    }

    public void Move(IFileSystemItem item, IFileSystemFolder newParent, int newIndex)
    {
        if (Equals(item.ParentFolder, newParent))
        {
            ToMutable(newParent).MoveChildInternal(_token, item.ParentFolder!.GetOrLoadContents().IndexOf(item), newIndex);
            return;
        }
        
        repository.Remove(_token, item);
        
        ToMutable(item.ParentFolder).RemoveChildInternal(_token, item);
        ToMutable(newParent).InsertChildInternal(_token, item, newIndex);
        ToMutable(item).SetParentInternal(_token, newParent);
        
        repository.Add(_token, item);
    }

    public void Rename(IFileSystemItem item, string newNameAndExtension)
    {
        repository.Remove(_token, item);
        ToMutable(item).SetNameInternal(_token, newNameAndExtension);
        repository.Add(_token, item);
    }

    public void Remove(IFileSystemItem item)
    {
        repository.Remove(_token, item);
        ToMutable(item.ParentFolder).RemoveChildInternal(_token, item);
        ToMutable(item).OnDeleted();
    }

    public IFileSystemFolder AddFolder(IFileSystemFolder parent, int indexInParent, string name)
    {
        var newFolder = itemFactory.CreateFolder(parent, name);
        AddItemInternal(parent, indexInParent, newFolder);
        return newFolder;
    }

    public IFileSystemFile AddFile(IFileSystemFolder parent, int indexInParent, string nameAndExtension)
    {
        var newFile = itemFactory.CreateFile(parent, nameAndExtension);
        AddItemInternal(parent, indexInParent, newFile);
        return newFile;
    }

    public IFileSystemItem AddFromPersistentData(IFileSystemFolder parent, IPersistentDictionary persistentDictionary)
    {
        var childName = persistentDictionary[IFileSystemItemFactory.PersistenceNameKey].GetValue<string>()
            .TryGetResult(out var result, out var error)
            ? result.Value
            : throw new InvalidOperationException("Unable to get name of storage item", error);
        
        if (repository.TryGetItem(parent.Path.ChildPath(childName), out _))
        {
            throw new InvalidOperationException("An item already exists at this path. This is likely an internal bug");
        }

        var newItem = itemFactory.CreateFromPersistentData(parent, persistentDictionary);
        AddItemInternal(parent, parent.GetOrLoadContents().Count, newItem);
        return newItem;
    }

    public async Task<IFileSystemItem?> GetOrLoad(FileSystemPath path, CancellationToken cancellationToken)
    {
        FileSystemPath loadedParent = path;
        IFileSystemItem? item;
        while (!repository.TryGetItem(loadedParent, out item) && loadedParent.Parent is { } parentPath)
        {
            loadedParent = parentPath;
        }

        if (item is null || item.Path == path)
        {
            return item;
        }

        string[] relativePath = path.SplitAfter(loadedParent);
        foreach (var child in relativePath)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }
            
            if (item is not IFileSystemFolder currentFolder)
            {
                throw new InvalidOperationException($"Expected '{item.Path}' to be a folder while resolving '{path}'.");
            }
            
            await currentFolder.GetOrLoadContentsAsync();
            if (!repository.TryGetItem(currentFolder.Path.ChildPath(child), out item))
            {
                throw new InvalidOperationException("Loading folder contents did not load child path");
            }
        }

        Debug.Assert(item.Path == path);
        return item;
    }

    internal static MutationToken GetTestingToken() => _token;

    private void AddItemInternal(IFileSystemFolder parent, int indexInParent, IFileSystemItem item)
    {
        ToMutable(parent).InsertChildInternal(_token, item, indexInParent);
        repository.Add(_token, item);
    }

    private static IMutableFileSystemItem ToMutable(IFileSystemItem? item)
    {
        if (item is not IMutableFileSystemItem mutable)
        {
            throw new InvalidOperationException("The storage graph can only change mutable storage items");
        }

        return mutable;
    }
    
    private static IMutableFileSystemFolder ToMutable(IFileSystemFolder? item)
    {
        if (item is not IMutableFileSystemFolder mutable)
        {
            throw new InvalidOperationException("The storage graph can only change mutable storage items");
        }

        return mutable;
    }
    
    private static IMutableFileSystemRootFolder ToMutable(IFileSystemRootFolder? folder)
    {
        if (folder is not IMutableFileSystemRootFolder mutable)
        {
            throw new InvalidOperationException("The storage graph can only change mutable storage items");
        }

        return mutable;
    }
    
    internal class MutationToken
    {
        static MutationToken()
        {
            _token = new MutationToken();
        }

        private MutationToken()
        {
        }
    }

    public void Dispose()
    {
        while (_rootFolders.Count > 0)
        {
            ReleaseRootFolder(_rootFolders.First().Key);
        }
    }
}