using System.Reflection;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface IPluginInstallation : IAsyncDisposable
{
    public VersionedPluginId PluginId { get; }

    public Assembly PluginAssembly { get; }
    
    public bool HasImplementations { get; }
    
    public void AddImplementation(IPlugin plugin);
}