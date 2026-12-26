using System.IO.Compression;
using System.Runtime.CompilerServices;
using Laminar.Contracts.Base;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Json;
using Microsoft.Extensions.Logging;
using CorvusJsonException = Corvus.Text.Json.JsonException;
using SystemJsonException = System.Text.Json.JsonException;

namespace Laminar.Implementation.Workspaces.PluginLoading.PluginSources;

internal sealed class LocalFolderSource(
    string name, 
    FileSystemPath path, 
    IFileSystem fileSystem,
    IExceptionHandler handler,
    IPluginInstaller installer,
    ISharedPluginContext sharedContext,
    ILogger<LocalFolderSource> logger) : IPluginSource
{
    private readonly Dictionary<VersionedPluginId, RepositoryPluginDetails> _pluginDetails = new();
    
    public string Name { get; } = name;

    public IReadOnlyCollection<VersionedPluginId> Plugins => _pluginDetails.Keys;
    
    public async IAsyncEnumerable<VersionedPluginId> Reload([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _pluginDetails.Clear();
        foreach (var pluginFile in fileSystem.EnumerateChildren(path, "*.plpkg"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            await using var fileStream = fileSystem.OpenRead(pluginFile);
            await using var zipArchive = new ZipArchive(fileStream, ZipArchiveMode.Read);
            if (zipArchive.GetEntry("manifest.json") is not { } manifestEntry)
            {
                await handler.OnExceptionAsync(new InvalidPluginFormatException(pluginFile.NameAndExtension), cancellationToken);
                continue;
            }

            await using var manifestStream = await manifestEntry.OpenAsync(cancellationToken);

            ManifestData manifest;
            try
            {
                manifest = ManifestData.Parse(manifestStream); 
            }
            catch (Exception ex) when (ex is CorvusJsonException or SystemJsonException)
            {
                await handler.OnExceptionAsync(ex, cancellationToken);
                continue;
            }
            
            VersionedPluginId pluginId;
            try
            {
                pluginId = new VersionedPluginId((string)manifest.Id, new SemanticVersion((string)manifest.Version));
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException)
            {
                await handler.OnExceptionAsync(ex, cancellationToken);
                continue;
            }

            if (string.IsNullOrWhiteSpace(pluginId.Name))
            {
                await handler.OnExceptionAsync(new InvalidOperationException("Empty plugin name"), cancellationToken);
                continue;
            }
            
            if (!_pluginDetails.TryAdd(pluginId, new RepositoryPluginDetails(manifest, pluginFile)))
            {
                logger.LogWarning("Plugin {PluginId} has already been added in this reload, skipping", pluginId);
                continue;
            }
            
            yield return pluginId;
        }
    }

    public bool HasPlugin(VersionedPluginId plugin) => _pluginDetails.ContainsKey(plugin);

    public async Task<MayError<IPluginInstallation>> InstallPlugin(
        VersionedPluginId pluginId,
        IPluginModificationContext context,
        CancellationToken ct = default)
    {
        if (!_pluginDetails.TryGetValue(pluginId, out var pluginDetails))
        {
            return new MayError<IPluginInstallation>(new PluginNotFoundException(pluginId, Name));
        }
        
        await using var archiveStream = fileSystem.OpenRead(pluginDetails.PackagePath);
        if (await sharedContext.ExtractPluginStreamToOfflineCache(archiveStream, pluginId, ct) is not { } pluginPath)
        {
            return new MayError<IPluginInstallation>(new InvalidOperationException($"Unable to stream plugin {pluginId} to offline cache"));
        }
        
        return await installer.InstallFromFolder(pluginPath, pluginId, context, ct);
    }

    public Task<ManifestData> GetManifest(VersionedPluginId plugin, CancellationToken cancellationToken = default) =>
        _pluginDetails.TryGetValue(plugin, out var pluginDetails)
            ? Task.FromResult(pluginDetails.Manifest)
            : Task.FromException<ManifestData>(new PluginNotFoundException(plugin, Name));

    private record RepositoryPluginDetails(ManifestData Manifest, FileSystemPath PackagePath);
}