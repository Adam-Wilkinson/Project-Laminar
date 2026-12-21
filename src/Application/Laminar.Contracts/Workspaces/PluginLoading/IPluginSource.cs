using Laminar.Domain;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Json;

namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface IPluginSource
{
    public string Name { get; }
    
    public IAsyncEnumerable<VersionedPluginId> Reload(CancellationToken cancellationToken = default);
    
    public IReadOnlyCollection<VersionedPluginId> Plugins { get; }
    
    public bool HasPlugin(VersionedPluginId plugin);
    
    public Task<MayError<IPluginInstallation>> InstallPlugin(VersionedPluginId pluginId, IPluginModificationContext context, CancellationToken cancellationToken = default);
    
    public Task<ManifestData> GetManifest(VersionedPluginId plugin, CancellationToken cancellationToken = default);
}