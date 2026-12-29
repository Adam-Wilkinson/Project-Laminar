using Laminar.Contracts.Scripting.NodeWrapping;

namespace Laminar.Contracts.Scripting;

public interface INodeCollection
{
    /// <summary>Tries to add the node to the collection</summary>
    /// <param name="nodeContainer">The node to add</param>
    /// <param name="keyOverride">The dictionary key to use within the collection. If null, this is determined internally</param>
    /// <returns>The actual dictionary key of the node, or null if the addition failed</returns>
    /// <remarks>If the node exists in the collection under a different dictionary key, this function returns null</remarks>
    public string? TryAddNode(INodeContainer nodeContainer, string? keyOverride = null);
    
    public bool DeleteNode(INodeContainer nodeContainer);
    
    public bool ContainsNode(INodeContainer nodeContainer);
}