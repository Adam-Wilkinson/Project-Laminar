using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Scripting;
using Laminar.Contracts.Scripting.NodeWrapping;
using Laminar.Domain.Exceptions;

namespace Laminar.Implementation.Scripting.UserActions;

internal readonly struct DeleteNodeAction(INodeContainer nodeContainer, INodeCollection nodes) : IUserAction
{
    public INodeContainer NodeContainer { get; } = nodeContainer;
    
    public Task<IUserActionExecutionOutcome> Execute(IActionContext context) => Task.FromResult(nodes.DeleteNode(NodeContainer)
        ? IUserActionExecutionOutcome.Success(new AddNodeAction(NodeContainer, nodes))
        : IUserActionExecutionOutcome.Ineffectual());

    public override string ToString() => $"Delete Node: {NodeContainer}";
}
