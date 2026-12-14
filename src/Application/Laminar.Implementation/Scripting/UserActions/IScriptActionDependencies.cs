using Laminar.Contracts.Workspaces;

namespace Laminar.Implementation.Scripting.UserActions;

public interface IScriptActionDependencies
{
    public IWritableNodeGraph? NodeGraph { get; }
    
    public IWorkspace Workspace { get; }
}