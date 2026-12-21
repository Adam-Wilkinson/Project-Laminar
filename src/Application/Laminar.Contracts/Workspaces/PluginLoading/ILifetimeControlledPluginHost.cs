using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

public interface ILifetimeControlledPluginHost : IPluginHost, IAsyncDisposable
{
}