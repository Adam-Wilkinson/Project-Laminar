using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Manages plugin installation, uninstallation, and lifecycle.
/// </summary>
public interface IPluginManager
{
    /// <summary>
    /// Gets the task representing the completion of plugin startup and restoration.
    /// </summary>
    public Task StartupTask { get; }

    /// <summary>
    /// Gets notifications related to plugin management.
    /// </summary>
    public INotifications Notifications { get; }

    /// <summary>
    /// Creates a scope for grouping plugin modifications into a single operation.
    /// </summary>
    /// <returns>A plugin modification scope.</returns>
    public IPluginModificationScope CreatePluginModificationScope();

    /// <summary>
    /// Gets the collection of currently installed plugins.
    /// </summary>
    public IInstalledPluginCollection InstalledPlugins { get; }

    /// <summary>
    /// Ensures that the specified plugin version is installed.
    /// </summary>
    /// <param name="pluginId">The versioned identifier of the plugin to install.</param>
    /// <returns>The result of the installation action.</returns>
    public Task<UserActionResult> EnsurePluginInstalled(VersionedPluginId pluginId);

    /// <summary>
    /// Uninstalls the specified plugin.
    /// </summary>
    /// <param name="pluginId">The identifier of the plugin to uninstall.</param>
    /// <returns>The result of the uninstallation action.</returns>
    public Task<UserActionResult> UninstallPlugin(string pluginId);
}