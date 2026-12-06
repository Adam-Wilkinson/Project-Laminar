using Laminar.Contracts.Base.ActionSystem;

namespace Laminar.Implementation.Workspaces.PluginLoading.Actions;

internal readonly struct UninstallPluginAction(string pluginId, PluginActionDependencies dependencies) : IUserAction
{
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        using var _ = dependencies.UserInstalledPluginsById.CreateModificationScope();
        if (!dependencies.UserInstalledPluginsById.Remove(pluginId, out var plugin))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }
        
        plugin.Uninstall();
        return Task.FromResult(IUserActionExecutionOutcome.Success(new InstallPluginAction(plugin.PluginId, dependencies)));
    }
}