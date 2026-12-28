namespace Laminar.Domain.Exceptions;

public class InvalidPluginIdException(string invalidPluginPluginId) : Exception($"The plugin name: \"{invalidPluginPluginId}\" is invalid")
{
    public string InvalidPluginId => invalidPluginPluginId;
}