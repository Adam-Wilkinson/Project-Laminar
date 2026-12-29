using System.Runtime.Loader;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Provides shared configuration and resources for plugin installation and loading.
/// </summary>
public interface ISharedPluginContext
{
    /// <summary>
    /// Gets the default assembly load context used for loading plugins.
    /// </summary>
    public AssemblyLoadContext DefaultLoadContext { get; }

    /// <summary>
    /// Gets the frontend dependencies available to plugins.
    /// </summary>
    public FrontendDependency FrontendDependency { get; }

    /// <summary>
    /// Gets the currently active platform.
    /// </summary>
    public Platforms CurrentPlatform { get; }

    /// <summary>
    /// Gets the directory used to store cached plugin files.
    /// </summary>
    public FileSystemPath OfflineCacheLocation { get; }

    /// <summary>
    /// Configures the shared plugin context.
    /// </summary>
    /// <param name="frontendDependency">The frontend dependencies available to plugins.</param>
    /// <param name="currentPlatform">The currently active platform.</param>
    /// <param name="assemblyLoadContext">The assembly load context used for plugins, or <see langword="null"/> to use the default context.</param>
    public void Configure(FrontendDependency frontendDependency, Platforms currentPlatform, AssemblyLoadContext? assemblyLoadContext);

    /// <summary>
    /// Extracts a plugin archive into the offline cache.
    /// </summary>
    /// <param name="stream">The stream containing the plugin archive.</param>
    /// <param name="pluginId">The versioned identifier of the plugin.</param>
    /// <param name="cancellationToken">A token used to cancel the extraction.</param>
    /// <returns>The directory containing the extracted plugin files.</returns>
    public Task<FileSystemPath?> ExtractPluginStreamToOfflineCache(Stream stream, VersionedPluginId pluginId, CancellationToken cancellationToken = default);
}