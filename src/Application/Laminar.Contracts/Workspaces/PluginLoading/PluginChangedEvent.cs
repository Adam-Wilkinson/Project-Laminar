namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Represents a handler for plugin change notifications.
/// </summary>
/// <param name="sender">The object that raised the event.</param>
/// <param name="e">The details of the plugin change.</param>
public delegate void PluginChangedEventHandler(object? sender, PluginChangedEventArgs e);

/// <summary>
/// Contains information about a change to an installed plugin.
/// </summary>
public class PluginChangedEventArgs : EventArgs
{
    /// <summary>
    /// Gets the workspace in which the plugin change occurred.
    /// </summary>
    public required IWorkspace ChangedWorkspace { get; init; }

    /// <summary>
    /// Gets the identifier of the affected plugin.
    /// </summary>
    public required string PluginId { get; init; }

    /// <summary>
    /// Gets the type of change that occurred.
    /// </summary>
    public required PluginChangedType ChangeType { get; init; }
}

/// <summary>
/// Specifies the type of change made to an installed plugin.
/// </summary>
public enum PluginChangedType
{
    /// <summary>
    /// A plugin was added.
    /// </summary>
    Added,

    /// <summary>
    /// A plugin was removed.
    /// </summary>
    Removed,

    /// <summary>
    /// An existing plugin was modified.
    /// </summary>
    Changed,
}