using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides operations for modifying installed plugins.
/// </summary>
public interface IPluginModificationContext
{
    /// <summary>
    /// Creates a host for the specified plugin.
    /// </summary>
    /// <param name="pluginId">The versioned identifier of the plugin.</param>
    /// <returns>A lifetime-controlled plugin host.</returns>
    public ILifetimeControlledPluginHost GetHost(VersionedPluginId pluginId);

    /// <summary>
    /// Removes an installed plugin and disposes its installation.
    /// </summary>
    /// <param name="pluginId">The identifier of the plugin to remove.</param>
    /// <returns><see langword="true"/> if the plugin was removed; otherwise, <see langword="false"/>.</returns>
    public Task<bool> RemovePlugin(string pluginId);
}