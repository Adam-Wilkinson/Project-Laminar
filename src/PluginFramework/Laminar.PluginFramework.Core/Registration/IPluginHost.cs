using Laminar.PluginFramework.NodeSystem;
using Laminar.PluginFramework.Serialization;
using Laminar.PluginFramework.UserInterface.UserInterfaceDefinitions;

namespace Laminar.PluginFramework.Registration;

/// <summary>
/// Defines a host which can have Project: Laminar classes from PlugIns registered with it
/// </summary>
public interface IPluginHost
{
    /// <summary>
    /// Adds a node to a specific menu group
    /// </summary>
    /// <typeparam name="TNode">The type of the <see cref="INode"/></typeparam>
    /// <param name="menuItemName">The name of the root menu to add this to</param>
    /// <param name="subItemName">The name of the sub menu to add this to</param>
    public void AddNodeToMenu<TNode>(string menuItemName, string? subItemName = null) where TNode : INode, new();

    /// <summary>
    /// Registers a node to be automatically used to convert between two types
    /// </summary>
    /// <typeparam name="TInput">The type which is input to the converter</typeparam>
    /// <typeparam name="TOutput">The type which is the output to the converter</typeparam>
    /// <typeparam name="TConverter">The <see cref="INode"/> which is used to convert</typeparam>
    /// <returns></returns>
    public bool TryAddTypeConverter<TInput, TOutput, TConverter>() where TConverter : INode;
    
    /// <summary>
    /// Registers a type with the type system, so it can be used within Project: Laminar and displayed to the user
    /// </summary>
    /// <param name="hexColor">The color used to represent the type</param>
    /// <param name="userFriendlyName">A user-friendly name that the type will be displayed as</param>
    /// <param name="defaultValue">The default value the type will take when none is specified</param>
    /// <param name="defaultEditor">The default interface to use to edit the type</param>
    /// <param name="defaultDisplay">The default interface used to display the type</param>
    /// <param name="serializer">The serializer used to write the type to disk</param>
    /// <typeparam name="T">The type that is being registered</typeparam>
    /// <returns>True if the type was successfully registered, false otherwise. Often fails if the type is already registered</returns>
    public bool RegisterType<T>(
        string hexColor, 
        string userFriendlyName, 
        T defaultValue, 
        IUserInterfaceDefinition defaultEditor, 
        IUserInterfaceDefinition defaultDisplay, 
        TypeSerializer<T>? serializer)
        where T : notnull;

    /// <summary>
    /// Registers an implementation of a data interface, used to display data to the user and potentially allow its modification.
    /// </summary>
    /// <param name="factory">A factory method that creates the interface</param>
    /// <typeparam name="TInterfaceDefinition">The interface definition that will resolve to this type</typeparam>
    /// <typeparam name="TData">The type of data that the interface shows</typeparam>
    /// <typeparam name="TInterface">The type of the implementation</typeparam>
    /// <returns></returns>
    public bool RegisterDataInterfaceFactory<TInterfaceDefinition, TData, TInterface>(Func<TInterface> factory)
        where TInterfaceDefinition : IUserInterfaceDefinition, new()
        where TData : notnull
        where TInterface : class;

    /// <summary>
    /// Registers a resource to be cleaned up when the plugin is uninstalled
    /// </summary>
    /// <param name="disposable">A disposable that cleans up the resource</param>
    public void RegisterCleanup(IDisposable disposable);

    /// <summary>
    /// Registers a resource to be cleaned up asynchronously when the plugin is uninstalled
    /// </summary>
    /// <param name="disposable">A disposable that cleans up the resource</param>
    public void RegisterCleanup(IAsyncDisposable disposable);
}
