using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;

namespace Laminar.Implementation.Workspaces.PluginLoading.Actions;

public record PluginActionDependencies(IWorkspace Workspace, IPluginLibrary PluginLibrary, IWritableInstalledPluginCollection UserInstalledPluginsById);