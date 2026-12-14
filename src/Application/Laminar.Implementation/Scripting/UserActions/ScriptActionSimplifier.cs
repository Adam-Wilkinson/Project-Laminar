using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;

namespace Laminar.Implementation.Scripting.UserActions;

internal class ScriptActionSimplifier : IUserActionSimplifier
{
    public IUserActionSimplification Simplify(IUserAction first, IUserAction second, IActionContext context) => (first, second) switch
    {
        (MoveNodeAction firstMove, MoveNodeAction secondMove) 
            when firstMove.NodeKey == secondMove.NodeKey => MergeMoves(firstMove, secondMove),
        
        (AddNodeAction addFirstAction, DeleteNodeAction deleteSecondAction)
            when NodesMatch(addFirstAction, deleteSecondAction, context) => IUserActionSimplification.Undoes(),
        
        (DeleteNodeAction deleteFirstAction, AddNodeAction addSecondAction) 
            when NodesMatch(addSecondAction, deleteFirstAction, context) => IUserActionSimplification.Undoes(),
        
        (SeverConnectionAction severFirstAction, EstablishConnectionAction establishSecondAction) 
            when ConnectionMatches(establishSecondAction, severFirstAction) => IUserActionSimplification.Undoes(),
        
        (EstablishConnectionAction establishFirstAction, SeverConnectionAction severSecondAction)
            when ConnectionMatches(establishFirstAction, severSecondAction) => IUserActionSimplification.Undoes(),
        
        _ => IUserActionSimplification.None(),
    };

    private static IUserActionSimplification MergeMoves(MoveNodeAction firstMove, MoveNodeAction secondMove)
    {
        var totalMove = firstMove.LocationDelta + secondMove.LocationDelta;

        if (totalMove.SquaredDistance() < double.Epsilon) return IUserActionSimplification.Undoes();

        return IUserActionSimplification.NewEffectiveAction(new MoveNodeAction(firstMove.NodeKey, totalMove));   
    }

    private static bool NodesMatch(AddNodeAction addAction, DeleteNodeAction deleteAction, IActionContext context) =>
        context.TryGetRegisteredDependency<IScriptActionDependencies>() is { NodeGraph: { } nodeGraph }
        && nodeGraph.TryGetNode(deleteAction.NodeKey, out var node)
        && node.PersistentData.Equals(addAction.NodeData);

    private static bool ConnectionMatches(EstablishConnectionAction establishAction, SeverConnectionAction severAction) 
        => Equals(establishAction.ConnectionData, severAction.ConnectionData);
}