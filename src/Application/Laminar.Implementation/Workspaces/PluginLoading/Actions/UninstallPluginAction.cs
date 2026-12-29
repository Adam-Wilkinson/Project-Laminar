using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;

namespace Laminar.Implementation.Workspaces.PluginLoading.Actions;

internal readonly struct UninstallPluginAction(string pluginId) : IUserAction
{
    public string PluginId => pluginId;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<PluginActionDependencies>() is not { } dependencies)
        {
            return IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(PluginActionDependencies), this));
        }

        using var scope = dependencies.Workspace.PluginManager.CreatePluginModificationScope();
        
        if (dependencies.UserInstalledPluginsById.GetPluginVersion(pluginId) is not { } installedVersion
            || !await scope.ModificationContext.RemovePlugin(pluginId))
        {
            return IUserActionExecutionOutcome.Ineffectual();
        }
        
        return IUserActionExecutionOutcome.Success(new InstallPluginAction(new VersionedPluginId(pluginId, installedVersion)));
    }
}