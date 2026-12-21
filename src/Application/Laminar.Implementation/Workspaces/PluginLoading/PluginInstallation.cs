using System.Reflection;
using System.Runtime.Loader;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Registration;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginInstallation(
    VersionedPluginId pluginId,
    FileSystemPath entrypointPath,
    IPluginModificationContext context,
    AssemblyLoadContext? defaultLoadContext)
    : IPluginInstallation
{
    private readonly PluginLoadContext _pluginLoadContext = new(entrypointPath, defaultLoadContext);
    private readonly ILifetimeControlledPluginHost _host = context.GetHost(pluginId);
    private readonly List<IPlugin> _implementations = [];
    
    private bool _isDisposed;
    private Assembly? _pluginAssembly;

    public VersionedPluginId PluginId { get; } = pluginId;

    public Assembly PluginAssembly => _isDisposed
        ? throw new ObjectDisposedException(nameof(PluginInstallation))
        : _pluginAssembly ??= _pluginLoadContext.LoadFromAssemblyPath(entrypointPath);

    public bool HasImplementations => _implementations.Count > 0;

    public async ValueTask DisposeAsync()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        try
        {
            await _host.DisposeAsync();
        }
        finally
        {
            _implementations.Clear();
            _pluginAssembly = null;
            _pluginLoadContext.Unload();
        }
    }

    public void AddImplementation(IPlugin plugin)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        plugin.Register(_host);
        _implementations.Add(plugin);
    }
}