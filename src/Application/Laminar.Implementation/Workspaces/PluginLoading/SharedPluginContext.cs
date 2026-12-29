using System.Runtime.Loader;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.DataManagement;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Registration;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class SharedPluginContext(IFileSystem fileSystem, ILogger<SharedPluginContext> logger) : ISharedPluginContext
{
    private bool _configured;
    private AssemblyLoadContext? _assemblyLoadContext;
    private FrontendDependency? _frontendDependency;
    private Platforms? _platforms;
    
    public AssemblyLoadContext DefaultLoadContext => _assemblyLoadContext ?? throw new InvalidOperationException("Plugin install context is not configured");
    
    public FrontendDependency FrontendDependency =>  _frontendDependency ?? throw new InvalidOperationException("Plugin install context is not configured");
    
    public Platforms CurrentPlatform =>  _platforms ?? throw new InvalidOperationException("Plugin install context is not configured");

    public FileSystemPath OfflineCacheLocation { get; } = DataLocations.LocalDataFolder.ChildPath("Plugins");

    public void Configure(FrontendDependency frontendDependency, Platforms currentPlatform,
        AssemblyLoadContext? assemblyLoadContext)
    {
        if (_configured) throw new InvalidOperationException("Plugin install context is already configured");
        
        _assemblyLoadContext = assemblyLoadContext ?? AssemblyLoadContext.Default;
        _frontendDependency = frontendDependency;
        _platforms = currentPlatform;
        
        _configured = true;
    }

    public async Task<FileSystemPath?> ExtractPluginStreamToOfflineCache(
        Stream stream, 
        VersionedPluginId pluginId, 
        CancellationToken cancellationToken = default)
    {
        var targetPath = OfflineCacheLocation.ChildPath(pluginId.Name).ChildPath(pluginId.Version.ToString());
        if (fileSystem.Exists(targetPath))
        {
            logger.LogWarning("Plugin version folder already exists at path {TargetPath}. Deleting existing folders", targetPath);
            fileSystem.Delete(targetPath);
        }

        await fileSystem.ExtractZipToDirectoryAsync(stream, targetPath, cancellationToken);
        return targetPath;
    }
}