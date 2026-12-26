using Laminar.Domain;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Json;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Represents a source of available plugins.
/// </summary>
public interface IPluginSource
{
    /// <summary>
    /// Gets the display name of the plugin source.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Reloads the source and enumerates its available plugins.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the reload operation.</param>
    /// <returns>An asynchronous sequence of available plugin identifiers.</returns>
    public IAsyncEnumerable<VersionedPluginId> Reload(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the plugins currently available from this source.
    /// </summary>
    public IReadOnlyCollection<VersionedPluginId> Plugins { get; }

    /// <summary>
    /// Determines whether the source provides the specified plugin version.
    /// </summary>
    /// <param name="plugin">The versioned identifier of the plugin.</param>
    /// <returns><see langword="true"/> if the plugin is available; otherwise, <see langword="false"/>.</returns>
    public bool HasPlugin(VersionedPluginId plugin);

    /// <summary>
    /// Installs a plugin from this source.
    /// </summary>
    /// <param name="pluginId">The versioned identifier of the plugin to install.</param>
    /// <param name="context">The context used to create and manage the plugin installation.</param>
    /// <param name="ct">A token used to cancel the installation.</param>
    /// <returns>The resulting plugin installation, or an error describing why the installation failed.</returns>
    public Task<MayError<IPluginInstallation>> InstallPlugin(VersionedPluginId pluginId, IPluginModificationContext context, CancellationToken ct = default);

    /// <summary>
    /// Gets the manifest of a plugin.
    /// </summary>
    /// <param name="plugin">The versioned identifier of the plugin.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>The plugin's manifest data.</returns>
    public Task<ManifestData> GetManifest(VersionedPluginId plugin, CancellationToken cancellationToken = default);
}