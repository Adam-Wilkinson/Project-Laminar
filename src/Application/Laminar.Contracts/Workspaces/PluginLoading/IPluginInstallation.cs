using System.Reflection;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Represents an installed plugin and manages its implementations and lifetime.
/// </summary>
public interface IPluginInstallation : IAsyncDisposable
{
    /// <summary>
    /// Gets the versioned identifier of the installed plugin.
    /// </summary>
    public VersionedPluginId PluginId { get; }

    /// <summary>
    /// Gets the plugin's entrypoint assembly.
    /// </summary>
    public Assembly PluginAssembly { get; }

    /// <summary>
    /// Gets whether the installation contains any registered plugin implementations.
    /// </summary>
    public bool HasImplementations { get; }

    /// <summary>
    /// Registers a plugin implementation with this installation.
    /// </summary>
    /// <param name="plugin">The plugin implementation to register.</param>
    public void AddImplementation(IPlugin plugin);
}