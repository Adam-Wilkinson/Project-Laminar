using System.Text.Json;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests.PluginSources.UnitTests;

public static class PluginSourceTestHelpers
{
    public static string CreateManifestJson(VersionedPluginId plugin)
        => CreateManifestJson(plugin.Name, plugin.Version.ToString());

    public static string CreateManifestJson(string name, string version)
        => JsonSerializer.Serialize(new
        {
            id = name,
            version
        });
    
    public static VersionedPluginId CreatePluginId(string name, string version)
        => new(name, new SemanticVersion(version));
}