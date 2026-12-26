using Laminar.Domain.Observables.Collections;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides access to plugin sources and aggregates their available plugins.
/// </summary>
public interface IPluginLibrary
{
    /// <summary>
    /// Gets the registered plugin sources in priority order.
    /// </summary>
    public IReadOnlyObservableList<IPluginSource> Sources { get; }

    /// <summary>
    /// Gets the plugin sources that are currently loading.
    /// </summary>
    public IReadOnlyObservableList<IPluginSource> CurrentlyLoadingSources { get; }

    /// <summary>
    /// Gets the plugins discovered across all registered sources.
    /// </summary>
    public IReadOnlyObservableList<IPluginInfo> LoadedPlugins { get; }

    /// <summary>
    /// Adds a plugin source to the library and loads its available plugins.
    /// </summary>
    /// <param name="source">The plugin source to add.</param>
    public Task AddSource(IPluginSource source);

    /// <summary>
    /// Removes a plugin source and its associated plugins from the library.
    /// </summary>
    /// <param name="source">The plugin source to remove.</param>
    public void RemoveSource(IPluginSource source);

    /// <summary>
    /// Changes the priority of a registered plugin source.
    /// </summary>
    /// <param name="source">The plugin source whose priority should change.</param>
    /// <param name="newPriority">The new priority, where zero represents the highest priority.</param>
    /// <returns><see langword="true"/> if the priority was changed or already matched; otherwise, <see langword="false"/>.</returns>
    bool ChangeSourcePriority(IPluginSource source, int newPriority);

    /// <summary>
    /// Finds a source that provides the specified plugin, from the highest-priority source that exists during the check
    /// </summary>
    /// <param name="pluginId">The versioned identifier of the plugin to find.</param>
    /// <param name="cancellationToken">A token used to cancel the search.</param>
    /// <returns>The first matching source in priority order, or <see langword="null"/> if no source provides the plugin.</returns>
    public Task<IPluginSource?> GetPluginSourceOrNull(VersionedPluginId pluginId, CancellationToken cancellationToken = default);
}