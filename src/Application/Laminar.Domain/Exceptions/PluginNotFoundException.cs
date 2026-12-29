using Laminar.Domain.ValueObjects;

namespace Laminar.Domain.Exceptions;

public class PluginNotFoundException(VersionedPluginId pluginId, string sourceName, Exception? innerException = null) 
    : Exception($"The plugin {pluginId} could not be found in source {sourceName}", innerException)
{
    public VersionedPluginId PluginId => pluginId;
    
    public string SourceName => sourceName;
}