using Laminar.Contracts.Scripting.NodeWrapping;

namespace Laminar.Contracts.Scripting;

public interface INodeCollection
{
    public void AddNode(INodeContainer nodeContainer, string? keyOverride = null);
    
    public bool DeleteNode(INodeContainer nodeContainer);
    
    public bool ContainsNode(INodeContainer nodeContainer);
}