using Laminar.Contracts.Storage.PersistentData;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Creates plugin sources from persistent data and provides access to the offline cache.
/// </summary>
public interface IPluginSourceFactory
{
    /// <summary>
    /// Gets the offline plugin cache source.
    /// </summary>
    public IPluginSource OfflineCache { get; }

    /// <summary>
    /// Creates a plugin source from its persisted configuration.
    /// </summary>
    /// <param name="persistentDictionary">The persisted data describing the plugin source.</param>
    /// <returns>The reconstructed plugin source.</returns>
    public IPluginSource FromPersistentData(IPersistentDictionary persistentDictionary);
}