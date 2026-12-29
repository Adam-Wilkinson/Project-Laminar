namespace Laminar.PluginFramework.UserInterface.UserInterfaceDefinitions;

public class StringViewer : IUserInterfaceDefinition
{
    public static readonly InterfaceData<StringViewer, object> DesignInstance = new() { Value =  "Default Value",  Name = "Default Name" };
    
    public interface IXamlTarget : IInterfaceData<StringViewer, object>;

    public Func<object, string> ToStringFunction { get; init; } = obj => obj.ToString() ?? string.Empty;

    public int MaxStringLength { get; set; } = 20;
}