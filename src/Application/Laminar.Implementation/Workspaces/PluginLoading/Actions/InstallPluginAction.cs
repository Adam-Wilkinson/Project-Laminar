using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.Workspaces.PluginLoading.Actions;

internal readonly struct InstallPluginAction(VersionedPluginId pluginId) : IUserAction
{
    public VersionedPluginId PluginId => pluginId;

    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<PluginActionDependencies>() is not { } dependencies)
        {
            return IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(PluginActionDependencies), this));
        }
        
        using var pluginScope = dependencies.Workspace.PluginManager.CreatePluginModificationScope();
        var currentVersion = dependencies.Workspace.PluginManager.InstalledPlugins.GetPluginVersion(pluginId.Name);
        if (currentVersion is { } installedPluginVersion && installedPluginVersion == pluginId.Version)
        {
            return IUserActionExecutionOutcome.Ineffectual();
        }

        if (await dependencies.PluginLibrary.GetPluginSourceOrNull(pluginId) is not { } pluginSource)
        {
            return IUserActionExecutionOutcome.Error(new Exception($"Plugin library could not find plugin {pluginId}"));
        }

        if (currentVersion is not null)
        {
            return await new CompoundAction(new UninstallPluginAction(pluginId.Name), this).Execute(context);
        }
        
        if (!(await pluginSource.InstallPlugin(pluginId, pluginScope.ModificationContext)).TryGetResult(out var newPlugin, out var ex))
        {
            return IUserActionExecutionOutcome.Error(ex);
        }

        dependencies.UserInstalledPluginsById.Add(newPlugin);
        return IUserActionExecutionOutcome.Success(new UninstallPluginAction(pluginId.Name));
    }
}