using Laminar.Domain.Observables.Collections;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides read-only access to installed plugins and their versions.
/// </summary>
public interface IInstalledPluginCollection : IReadOnlyObservableBag<string>
{
    /// <summary>
    /// Occurs when an installed plugin is added, removed, or changed.
    /// </summary>
    public event PluginChangedEventHandler? Changed;

    /// <summary>
    /// Gets an observable value representing the installed version of a plugin.
    /// </summary>
    /// <param name="pluginId">The name of the plugin.</param>
    /// <returns>An observable value containing the installed version, or <see langword="null"/> if the plugin is not installed.</returns>
    public IReadOnlyObservableValue<SemanticVersion?> GetPluginVersionObservable(string pluginId);

    /// <summary>
    /// Gets the installed version of a plugin.
    /// </summary>
    /// <param name="pluginId">The name of the plugin.</param>
    /// <returns>The installed version, or <see langword="null"/> if the plugin is not installed.</returns>
    public SemanticVersion? GetPluginVersion(string pluginId);

    /// <summary>
    /// Gets the versioned identifiers of all installed plugins.
    /// </summary>
    /// <returns>An enumerable of installed plugin identifiers and their versions.</returns>
    public IEnumerable<VersionedPluginId> GetVersionedPlugins();
}