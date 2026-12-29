using System.Reflection;
using System.Runtime.Loader;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginLoadContext(string pluginPath, AssemblyLoadContext? defaultLoadContext) 
    : AssemblyLoadContext(isCollectible: true)
{
    private readonly AssemblyDependencyResolver _resolver = new(pluginPath);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name is "Laminar.PluginFramework.Core")
        {
            return defaultLoadContext?.LoadFromAssemblyName(assemblyName);
        }
        
        var assemblyPath = _resolver.ResolveAssemblyToPath(assemblyName);
        return assemblyPath is not null ? LoadFromAssemblyPath(assemblyPath) : defaultLoadContext?.LoadFromAssemblyName(assemblyName);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var libraryPath = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return libraryPath is not null ? LoadUnmanagedDllFromPath(libraryPath) : IntPtr.Zero;
    }
}