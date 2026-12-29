using System.Runtime.CompilerServices;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Json;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Workspaces.PluginLoading.PluginSources;

internal sealed class OfflineCacheSource(
    IFileSystem fileSystem,
    ISharedPluginContext sharedContext,
    IPluginInstaller pluginInstaller,
    ILogger<OfflineCacheSource> logger) : IPluginSource
{
    private readonly HashSet<VersionedPluginId> _plugins = [];
    
    public string Name => "Offline Cache";

    public async IAsyncEnumerable<VersionedPluginId> Reload([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _plugins.Clear();
        cancellationToken.ThrowIfCancellationRequested();
        
        if (!fileSystem.Exists(sharedContext.OfflineCacheLocation))
        {
            fileSystem.CreateDirectory(sharedContext.OfflineCacheLocation);
        }
        else if (!fileSystem.IsDirectory(sharedContext.OfflineCacheLocation))
        {
            throw new DirectoryNotFoundException(
                $"Could not create offline cache '{sharedContext.OfflineCacheLocation}' due to an existing file");
        }
        
        foreach (var pluginFolder in fileSystem.EnumerateChildren(sharedContext.OfflineCacheLocation))
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            if (!fileSystem.IsDirectory(pluginFolder))
                continue;
            
            var pluginName = pluginFolder.NameAndExtension;
            foreach (var versionFolder in fileSystem.EnumerateChildren(pluginFolder))
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                if (!fileSystem.IsDirectory(versionFolder) ||
                    !SemanticVersion.TryParse(versionFolder.NameAndExtension, out var version)) continue;

                var plugin = new VersionedPluginId(pluginName, version);
                if (!_plugins.Add(plugin))
                {
                    logger.LogWarning("Plugin {PluginId} has already been added in this reload, skipping", plugin);
                    continue;
                }
                
                yield return plugin;
            }
        }
    }

    public IReadOnlyCollection<VersionedPluginId> Plugins => _plugins;

    public bool HasPlugin(VersionedPluginId plugin) => _plugins.Contains(plugin);

    public Task<MayError<IPluginInstallation>> InstallPlugin(
        VersionedPluginId pluginId, 
        IPluginModificationContext context,
        CancellationToken ct = default)
    {
        var pluginPath = sharedContext.OfflineCacheLocation
            .ChildPath(pluginId.Name)
            .ChildPath(pluginId.Version.ToString());
        
        return pluginInstaller.InstallFromFolder(pluginPath, pluginId, context, ct);
    }

    public async Task<ManifestData> GetManifest(VersionedPluginId plugin, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        var manifestPath = sharedContext.OfflineCacheLocation
            .ChildPath(plugin.Name)
            .ChildPath(plugin.Version.ToString())
            .ChildPath("manifest.json");
        
        await using var manifestStream = fileSystem.OpenRead(manifestPath);
        return ManifestData.Parse(manifestStream);
    }
}