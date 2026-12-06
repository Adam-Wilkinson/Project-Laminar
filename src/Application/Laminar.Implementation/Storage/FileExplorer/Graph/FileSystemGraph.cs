using System.Diagnostics;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Storage.FileExplorer.Graph;

internal sealed class FileSystemGraph(
    IMutableFileSystemItemRepository repository,
    IFileSystemItemFactory itemFactory) : IFileSystemGraph, IDisposable
{
    private static MutationToken _token = null!;
    private readonly Dictionary<FileSystemPath, RootFolderHandle> _rootFolders = [];

    public IFileSystemFolder CreateRootFolder(IFileSystemFolderDefinition definition)
    {
        if (_rootFolders.ContainsKey(definition.Path))
        {
            throw new InvalidOperationException("Root folder already registered");
        }
        
        var newRoot = itemFactory.CreateRootFolder(definition);
        _rootFolders.Add(definition.Path, newRoot);
        repository.Add(_token, newRoot.Folder);
        return newRoot.Folder;
    }

    public bool ReleaseRootFolder(FileSystemPath folderPath, RemoveFolderBehaviors behaviors = RemoveFolderBehaviors.None)
    {
        if (!_rootFolders.Remove(folderPath, out var rootFolder))
        {
            return false;
        }
        
        rootFolder.Disposable.Dispose();
        repository.Remove(_token, rootFolder.Folder);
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
        ToMutable(item).SetStatusInternal(_token, FileSystemItemStatus.Deleted);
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