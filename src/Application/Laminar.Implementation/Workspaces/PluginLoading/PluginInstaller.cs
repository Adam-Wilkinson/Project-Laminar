using System.Reflection;
using Laminar.Contracts.Base;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Json;
using Laminar.PluginFramework.Registration;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginInstaller(
    IFileSystem fileSystem, 
    IAssemblyTypeScanner assemblyTypeScanner,
    ISharedPluginContext sharedContext,
    ILogger<PluginInstaller> logger) : IPluginInstaller
{
    public async Task<MayError<IPluginInstallation>> InstallFromFolder(
        FileSystemPath pluginPath, 
        VersionedPluginId pluginId,
        IPluginModificationContext context,
        CancellationToken cancellationToken)
    {
        var manifestPath = pluginPath.ChildPath("manifest.json");
        if (!fileSystem.Exists(manifestPath))
            return new MayError<IPluginInstallation>(new InvalidOperationException("Could not find plugin manifest"));
        
        await using var manifestFile = fileSystem.OpenRead(manifestPath);
        cancellationToken.ThrowIfCancellationRequested();
        var manifest = ManifestData.Parse(manifestFile);
        var entrypointPath = pluginPath.ChildPath((string)manifest.Entrypoint);

        var installation = new PluginInstallation(pluginId, entrypointPath, context, sharedContext.DefaultLoadContext);

        Type[] assemblyTypes;
        try
        {
            assemblyTypes = assemblyTypeScanner.GetTypes(installation.PluginAssembly);
        }
        catch (ReflectionTypeLoadException ex)
        {
            await installation.DisposeAsync();
            return new MayError<IPluginInstallation>(ex);
        }
        
        foreach (var type in assemblyTypes)
        {
            if (!typeof(IPlugin).IsAssignableFrom(type) || type.IsInterface || type.IsAbstract ||
                type.ContainsGenericParameters) continue;

            if (type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, []) is null)
            {
                logger.LogWarning("The type {Type} implements IPlugin but has no public parameterless constructor, so cannot be instantiated", type);
                continue;
            }

            try
            {
                if (Activator.CreateInstance(type) is not IPlugin implementation)
                {
                    logger.LogWarning("Unknown error creating type {Type}", type);
                    continue;
                }
                
                installation.AddImplementation(implementation);
            }
            catch (Exception ex)
            {
                await installation.DisposeAsync();
                return new MayError<IPluginInstallation>(ex);
            }
        }
        
        if (!installation.HasImplementations)
        {
            await installation.DisposeAsync();
            return new MayError<IPluginInstallation>(
                new InvalidOperationException($"The plugin at path '{pluginPath}' has no implementation"));
        }

        return new MayError<IPluginInstallation>(installation);
    }

    public async Task<MayError<IPluginInstallation>> InstallFromArchive(
        Stream archiveStream, 
        VersionedPluginId pluginId,
        IPluginModificationContext context,
        CancellationToken cancellationToken)
    {
        var pluginPath = sharedContext.OfflineCacheLocation.ChildPath(pluginId.Name).ChildPath(pluginId.Version.ToString());
        await fileSystem.ExtractZipToDirectoryAsync(archiveStream, pluginPath, cancellationToken);
        return await InstallFromFolder(pluginPath, pluginId, context, cancellationToken);
    }
}