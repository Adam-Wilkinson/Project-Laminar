using System.Runtime.Loader;
using Laminar.PluginFramework.Registration;

namespace Laminar.Contracts.Workspaces.PluginLoading;

/// <summary>
/// Initializes the plugin source infrastructure and registers configured plugin sources.
/// </summary>
public interface IPluginSourceStartupService
{
    /// <summary>
    /// Configures the shared plugin context and initializes the available plugin sources.
    /// </summary>
    /// <param name="frontend">The frontend dependencies used by plugins.</param>
    /// <param name="defaultLoadContext">The default assembly load context used for plugin loading.</param>
    public Task Initialize(FrontendDependency frontend, AssemblyLoadContext? defaultLoadContext);
}