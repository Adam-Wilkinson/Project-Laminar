using System.Diagnostics.CodeAnalysis;
using Laminar.Contracts.Workspaces.PluginLoading;
    
namespace Laminar.Implementation.Workspaces.PluginLoading;

/// <summary>
/// Provides functionality for modifying the collection of installed plugins.
/// </summary>
public interface IWritableInstalledPluginCollection : IInstalledPluginCollection
{
    /// <summary>
    /// Adds an installed plugin to the collection.
    /// </summary>
    /// <param name="installation">The plugin installation to add.</param>
    public void Add(IPluginInstallation installation);

    /// <summary>
    /// Attempts to retrieve an installed plugin.
    /// </summary>
    /// <param name="pluginId">The name of the plugin.</param>
    /// <param name="installation">The retrieved installation, or <see langword="null"/> if not found.</param>
    /// <returns><see langword="true"/> if the plugin was found; otherwise, <see langword="false"/>.</returns>
    public bool TryGetInstallation(string pluginId, [MaybeNullWhen(false)] out IPluginInstallation installation);

    /// <summary>
    /// Removes an installed plugin from the collection.
    /// </summary>
    /// <param name="pluginId">The name of the plugin to remove.</param>
    /// <param name="installation">The removed installation, or <see langword="null"/> if not found.</param>
    /// <returns><see langword="true"/> if the plugin was removed; otherwise, <see langword="false"/>.</returns>
    public bool Remove(string pluginId, [MaybeNullWhen(false)] out IPluginInstallation installation);

    /// <summary>
    /// Creates a scope that groups plugin modifications into a single batch of change notifications.
    /// </summary>
    /// <returns>A disposable scope that ends the modification batch when disposed.</returns>
    public IDisposable CreateModificationScope();
}