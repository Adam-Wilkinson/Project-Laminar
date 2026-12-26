using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// An <see cref="IPluginHost"/> that keeps all of its registrations and can be disposed to remove them all
/// </summary>
public interface ILifetimeControlledPluginHost : IPluginHost, IAsyncDisposable
{
}