using Laminar.Contracts.Base.ActionSystem;
using Laminar.Domain.Exceptions;

namespace Laminar.Implementation.Workspaces.PluginLoading.Actions;

internal readonly struct UninstallPluginAction(string pluginId) : IUserAction
{
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        if (context.TryGetRegisteredDependency<PluginActionDependencies>() is not { } dependencies)
        {
            return Task.FromResult(IUserActionExecutionOutcome.Error(new ActionDependencyNotFoundException(typeof(PluginActionDependencies), this)));
        }

        using var _ = dependencies.UserInstalledPluginsById.CreateModificationScope();
        if (!dependencies.UserInstalledPluginsById.Remove(pluginId, out var plugin))
        {
            return Task.FromResult(IUserActionExecutionOutcome.Ineffectual());
        }
        
        plugin.Uninstall();
        return Task.FromResult(IUserActionExecutionOutcome.Success(new InstallPluginAction(plugin.PluginId)));
    }
}