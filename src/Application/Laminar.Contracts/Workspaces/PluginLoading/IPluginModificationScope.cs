namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Represents a scope for performing plugin modifications.
/// </summary>
public interface IPluginModificationScope : IDisposable
{
    /// <summary>
    /// Gets the context used to perform plugin modifications within this scope.
    /// </summary>
    public IPluginModificationContext ModificationContext { get; }
}