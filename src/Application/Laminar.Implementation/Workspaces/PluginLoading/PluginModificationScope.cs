using Laminar.Contracts.Base;
using Laminar.Contracts.Base.UserInterface;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.PluginFramework.Serialization;

namespace Laminar.Implementation.Workspaces.PluginLoading;

internal sealed class PluginModificationScope(
    IWorkspace workspace,
    IWritableInstalledPluginCollection pluginCollection,
    ITypeInfoStore typeInfoStore,
    ISerializer serializer,
    IDataInterfaceFactory dataInterfaceFactory) 
    : IPluginModificationScope
{
    private readonly CompositeDisposable _disposables =
    [
        dataInterfaceFactory.CreateRegistrationScope(),
        pluginCollection.CreateModificationScope()
    ];
    
    public IPluginModificationContext ModificationContext { get; } =
        new Context(workspace, pluginCollection, typeInfoStore, dataInterfaceFactory, serializer);
    
    public void Dispose()
    {
        _disposables.Dispose();
    }

    private class Context(
        IWorkspace workspace,
        IWritableInstalledPluginCollection pluginCollection,
        ITypeInfoStore typeInfoStore, 
        IDataInterfaceFactory dataInterfaceFactory, 
        ISerializer serializer) : IPluginModificationContext
    {
        public ILifetimeControlledPluginHost GetHost(VersionedPluginId pluginId)
            => new PluginHost(pluginId, workspace.NodeManager, typeInfoStore, dataInterfaceFactory, serializer);
        
        public async Task<bool> RemovePlugin(string pluginId)
        {
            if (!pluginCollection.Remove(pluginId, out var installation)) return false;
            await installation.DisposeAsync();
            return true;

        }
    }
}