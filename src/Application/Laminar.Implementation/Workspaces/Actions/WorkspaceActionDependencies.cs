using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.Actions;

public record WorkspaceActionDependencies(
    IWorkspaceManager WorkspaceManager, 
    IPersistentValue<List<FileSystemPath>> AllPaths,
    IFileSystem FileSystem);