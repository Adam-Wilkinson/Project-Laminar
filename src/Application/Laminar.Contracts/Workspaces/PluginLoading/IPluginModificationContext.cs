using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface IPluginModificationContext
{
    public ILifetimeControlledPluginHost GetHost(VersionedPluginId pluginId);
    
    public Task<bool> RemovePlugin(string pluginId);
}