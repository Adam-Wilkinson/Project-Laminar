using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading.PluginSources;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.Workspaces.PluginLoading;

public class PluginSourceFactory(IServiceProvider serviceProvider) : IPluginSourceFactory
{
    private const string IdKey = "id";
    private const string PathKey = "path";
    private const string ProviderKey = "provider";

    public IPluginSource OfflineCache { get; } = ActivatorUtilities.CreateInstance<OfflineCacheSource>(serviceProvider);

    public IPluginSource FromPersistentData(IPersistentDictionary persistentDictionary)
    {
        var id = persistentDictionary.GetValueOrThrow<string>(IdKey);
        var path = persistentDictionary.GetValueOrThrow<FileSystemPath>(PathKey);
        return persistentDictionary.GetValueOrThrow<string>(ProviderKey) switch
        {
            "filesystem" or "local" => ActivatorUtilities.CreateInstance<LocalFolderSource>(serviceProvider, id, path),
            var unknown => throw new InvalidOperationException($"Cannot create plugin repository for type {unknown}")
        };
    }
}