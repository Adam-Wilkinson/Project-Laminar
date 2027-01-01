using System.ComponentModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Laminar.Avalonia.ViewModels.Contracts;
using Laminar.Avalonia.ViewModels.Primitives;
using Laminar.Avalonia.ViewModels.Services;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Workspaces;
using Laminar.Domain.Observables.Collections;

namespace Laminar.Avalonia.ViewModels;

public partial class FileNavigatorItemViewModel(
    FileSystemItemType itemType, 
    IFileBrowser fileBrowser, 
    FileExplorerLoadingQueue loadingQueue, 
    Func<FileSystemItemType, FileNavigatorItemViewModel> factory) 
    : ViewModelBase, ITreeViewItemViewModel
{
    public static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();
    private static readonly NamesEqualComparer NamesEqual = new();
    
    private readonly Lock _stateLock = new();

    private string _name = itemType.DefaultItemName;

    public FileNavigatorItemInitializationState InitializationState { get; private set; } = FileNavigatorItemInitializationState.Uninitialized;

    public FileNavigatorItemViewModel? Parent { get; private set; }
    
    public IOpenFileService? OpenFileService { get; set; }

    public bool CanChangeIsEnabled => CoreItem?.ParentFolder is null or { IsEffectivelyEnabled: true };

    public bool IsEffectivelyEnabled => CoreItem?.IsEffectivelyEnabled ?? false;
    
    public bool HasCoreItem => CoreItem is not null;

    public bool IsFolder => CoreItem is IFileSystemFolder;
    
    public bool CanExecuteOpenCommand => CoreItem is IFileSystemFile && !IsOpen;
    
    public FileSystemItemType Type => itemType;
    
    [ObservableProperty]
    public partial bool NameBeingSet { get; set; } = true;

    [ObservableProperty]
    public partial IObservableList<FileNavigatorItemViewModel>? Children { get; private set; }

    [ObservableProperty] 
    public partial IWorkspace? Workspace { get; set; }

    [ObservableProperty] 
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    public partial bool IsOpen { get; private set; }
    
    public bool IsExpanded
    {
        get => (CoreItem as IFileSystemFolder)?.IsExpanded ?? false;
        set
        {
            if (CoreItem is not IFileSystemFolder folder) return;

            if (value)
            {
                EnsureChildrenLoaded();
            }
            
            if (folder.IsExpanded == value)
                return;

            folder.IsExpanded = value;
        }
    }

    public bool IsEnabled
    {
        get => CoreItem?.IsEnabled ?? false;
        set => CoreItem?.IsEnabled = value;
    }

    public string Name
    {
        get => _name;
        set
        {
            if (!SetName(value)) return;

            if (CoreItem is not null && _name != CoreItem.UserFriendlyName)
            {
                Dispatcher.UIThread.InvokeAsync(async () => await fileBrowser.Rename(CoreItem, Name));
            }
        }
    }

    public IFileSystemItem? CoreItem
    {
        get;
        set
        {
            if (field is not null)
                throw new InvalidOperationException("Cannot initialize an item view model that already has core item");

            field = value;
            if (field is null) throw new ArgumentNullException();
            InitializationState = FileNavigatorItemInitializationState.HasCoreItem;
            
            NameBeingSet = false;
            Name = field.UserFriendlyName;
            if (GetOpenFileService() is { } ofs && field is IFileSystemFile fileCoreItem)
            {
                IsOpen = ofs.FileIsOpen(fileCoreItem);
                ofs.OpenFilesChanged += OpenFilesChanged;
            }

            field.PropertyChanged += OnCoreItemPropertyChanged;
            
            OnPropertyChanged(nameof(CanChangeIsEnabled));
            OnPropertyChanged(nameof(IsEffectivelyEnabled));
            OnPropertyChanged(nameof(IsEnabled));
            OpenCommand.NotifyCanExecuteChanged();
            AddItemCommand.NotifyCanExecuteChanged();
            
            if (IsExpanded)
            {
                EnsureChildrenLoaded();
            }
        }
    }

    [RelayCommand(CanExecute = nameof(IsFolder))]
    private void AddItem(FileSystemItemType newItemType)
    {
        IsExpanded = true;
        Children?.Add(factory(newItemType));
    }

    [RelayCommand(CanExecute = nameof(CanExecuteOpenCommand))]
    private async Task Open()
    {
        if (CoreItem is IFileSystemFile coreFile && GetOpenFileService() is { } ofs)
        {
            await ofs.RequestOpenFile(coreFile);
        }
    }
    
    [RelayCommand]
    private void Rename() => NameBeingSet = true;

    [RelayCommand]
    private Task<UserActionResult> Delete() =>
        CoreItem is null ? Task.FromResult(UserActionResult.Success()) : fileBrowser.Delete(CoreItem);

    [RelayCommand(CanExecute = nameof(HasCoreItem))]
    private void OpenInSystemFileBrowser()
    {
        if (CoreItem is not null) fileBrowser.OpenInSystemFileBrowser(CoreItem);
    }

    public void Refresh()
    {
        CoreItem?.Refresh();
        
        foreach (var child in Children ?? Enumerable.Empty<FileNavigatorItemViewModel>())
        {
            child.Refresh();
        }
    }

    private async Task InitializeFromName()
    {
        if (Parent?.CoreItem is not IFileSystemFolder parentFolder
            || Parent.Children?.IndexOf(this) is not { } indexInParent)
        {
            throw new InvalidOperationException();
        }

        SetName(_name);
        var actionResult = await fileBrowser.Add(_name, parentFolder, indexInParent, Type);
        if (actionResult is not UserActionValueResult<IFileSystemItem> successfulAction)
            throw new InvalidOperationException();
        
        CoreItem = successfulAction.Value;
    }
    
    public async Task EnsureChildrenLoadedAsync()
    {
        IFileSystemFolder folder;
        lock (_stateLock)
        {
            if (InitializationState >= FileNavigatorItemInitializationState.ChildrenLoading) return;
            if (CoreItem is not IFileSystemFolder coreFolder)
            {
                InitializationState = FileNavigatorItemInitializationState.ChildrenContentsLoaded;
                return;
            }

            folder = coreFolder;
            InitializationState = FileNavigatorItemInitializationState.ChildrenLoading;
        }

        var mapped = (await folder.GetOrLoadContentsAsync()).ObservableMap(x =>
        {
            var result = factory(x.Info);
            result.CoreItem = x;
            return result;
        });

        var children = new SourcedObservableList<FileNavigatorItemViewModel>(mapped, NamesEqual);
        
        await Dispatcher.UIThread.InvokeAsync(() => Children = children, DispatcherPriority.ContextIdle);
        RegisterSubscription(children.SubscribeForEach(OnChildAdded));

        lock (_stateLock)
        {
            InitializationState = FileNavigatorItemInitializationState.ChildrenContentsUnloaded;
        }
    }
    
    public async Task LoadChildrenContentsAsync()
    {
        lock (_stateLock)
        {
            if (Children is null)
            {
                InitializationState = FileNavigatorItemInitializationState.ChildrenContentsLoaded;
                return;
            }

            if (InitializationState != FileNavigatorItemInitializationState.ChildrenContentsUnloaded) return;
            InitializationState = FileNavigatorItemInitializationState.ChildrenContentsLoading;
        }
        
        foreach (var child in Children)
        {
            await child.EnsureChildrenLoadedAsync();
        }

        lock (_stateLock)
        {
            InitializationState = FileNavigatorItemInitializationState.ChildrenContentsLoaded;
        }
    }

    public void ResetLoadState()
    {
        lock (_stateLock)
        {
            InitializationState = CoreItem is null
                ? FileNavigatorItemInitializationState.Uninitialized
                : FileNavigatorItemInitializationState.HasCoreItem;
        }
    }

    private void OnChildAdded(FileNavigatorItemViewModel child)
    {
        if (Children is null) return;
        child.Parent = this;
        if (!child.HasCoreItem)
        {
            child.SetName(CreateUniqueChildName(child.Type.DefaultItemName));
        }
    }

    private bool SetName(string name)
    {
        if (name == _name) return false;
        _name = name;
        OnPropertyChanged(nameof(Name));
        return true;
    }
    
    private void EnsureChildrenLoaded()
    {
        loadingQueue.Queue(this);
    }
    
    private IOpenFileService? GetOpenFileService()
    {
        FileNavigatorItemViewModel? currentTarget = this;
        var ofs = OpenFileService;
        while (ofs is null && currentTarget is not null)
        {
            ofs = currentTarget.OpenFileService;
            currentTarget = currentTarget.Parent;
        }

        return ofs;
    }

    private void OnCoreItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (CoreItem is null) return;
        switch (e.PropertyName)
        {
            case nameof(IFileSystemItem.UserFriendlyName):
                Name = CoreItem.UserFriendlyName;
                break;
            case nameof(IFileSystemFolder.IsExpanded):
                OnPropertyChanged(nameof(IsExpanded));
                break;
            case nameof(IFileSystemItem.IsEnabled):
                OnPropertyChanged(nameof(IsEnabled));
                break;
            case nameof(IFileSystemItem.IsEffectivelyEnabled):
                OnPropertyChanged(nameof(IsEffectivelyEnabled));
                OnPropertyChanged(nameof(CanChangeIsEnabled));
                UpdateChildrenCanChangeIsEnabled();
                break;
        }
    }

    private void UpdateChildrenCanChangeIsEnabled()
    {
        if (Children is null) return;
        
        foreach (var child in Children)
        {
            child.OnPropertyChanged(nameof(CanChangeIsEnabled));
        }
    }
    
    private void OpenFilesChanged(object? sender, EventArgs _) 
        => IsOpen = CoreItem is IFileSystemFile coreFile && (GetOpenFileService()?.FileIsOpen(coreFile) ?? false);

    partial void OnNameBeingSetChanged(bool value)
    {
        lock (_stateLock)
        {
            if (value || InitializationState != FileNavigatorItemInitializationState.Uninitialized) return;
            InitializationState = FileNavigatorItemInitializationState.LoadingCoreItem;   
        }
        Dispatcher.UIThread.InvokeAsync(InitializeFromName);
    }

    private string CreateUniqueChildName(string name)
    {
        if (Children is null) return name;
        var numberInBrackets = 0;
        var uniqueName = name;
        while (Children.Any(x => x.Name == uniqueName))
        {
            uniqueName = $"{name} ({++numberInBrackets})";
        }

        return uniqueName;
    }

    private class NamesEqualComparer : IEqualityComparer<FileNavigatorItemViewModel>
    {
        public bool Equals(FileNavigatorItemViewModel? x, FileNavigatorItemViewModel? y) 
            => Equals(x?.Name, y?.Name);

        public int GetHashCode(FileNavigatorItemViewModel obj) => obj.Name.GetHashCode();
    }
}

public enum FileNavigatorItemInitializationState
{
    Uninitialized,
    LoadingCoreItem,
    HasCoreItem,
    ChildrenLoading,
    ChildrenContentsUnloaded,
    ChildrenContentsLoading,
    ChildrenContentsLoaded,
}