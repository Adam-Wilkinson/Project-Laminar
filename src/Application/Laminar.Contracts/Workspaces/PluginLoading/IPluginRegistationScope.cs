namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface IPluginModificationScope : IDisposable
{
    public IPluginModificationContext ModificationContext { get; }
}