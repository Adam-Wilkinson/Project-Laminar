using Laminar.Contracts.Storage.PersistentData;
using Laminar.Domain;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Extensions;

public static class VersionedPluginIdExtensions
{
    private const string PluginIdKey = "plugin";
    private const string PluginVersionKey = "plugin-version";

    extension(VersionedPluginId pluginId)
    {
        public IPersistentDictionary CreatePluginData(IEncodableDataFactory dataFactory)
        {
            var dictionary = dataFactory.GetEncodableData<IPersistentDictionary>();
            dictionary[PluginIdKey].GetValueOrInitialize(pluginId.Name);
            dictionary[PluginVersionKey].GetValueOrInitialize(pluginId.Version);
            return dictionary;
        }
        
        public static MayError<VersionedPluginId> ReadPluginData(IPersistentDataPoint data)
        {
            var dictionary = data.GetOrCreateCollection<IPersistentDictionary>();
            if (!dictionary[PluginIdKey].GetValue<string>().TryGetResult(out var pluginName, out var nameException))
            {
                return new MayError<VersionedPluginId>(nameException);
            }

            if (!dictionary[PluginVersionKey].GetValue<SemanticVersion>()
                    .TryGetResult(out var pluginVersion, out var versionException))
            {
                return new MayError<VersionedPluginId>(versionException);
            }
        
            return new VersionedPluginId(pluginName.Value, pluginVersion.Value);
        }
    }
}