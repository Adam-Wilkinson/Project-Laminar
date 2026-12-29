using System.Diagnostics.CodeAnalysis;
using Laminar.Domain.Observables.Collections;
using Laminar.Domain.Observables.Value;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides information about a plugin and its available versions.
/// </summary>
public interface IPluginInfo
{
    /// <summary>
    /// Gets the plugin's identifier.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets all available versions of the plugin, ordered from newest to oldest.
    /// </summary>
    public IReadOnlyObservableList<SemanticVersion> AllVersions { get; }

    /// <summary>
    /// Gets an observable value containing the latest available version, or <see langword="null"/> if no versions are available.
    /// </summary>
    public IReadOnlyObservableValue<SemanticVersion?> LatestVersion { get; }

    /// <summary>
    /// Checks whether a specific version of the plugin is available.
    /// </summary>
    /// <param name="version">The version to look for.</param>
    /// <param name="sources">The sources providing the version, or <see langword="null"/> if not found.</param>
    /// <returns><see langword="true"/> if the version is available; otherwise, <see langword="false"/>.</returns>
    public bool HasVersion(SemanticVersion version, [NotNullWhen(true)] out IReadOnlyList<IPluginSource>? sources);
}