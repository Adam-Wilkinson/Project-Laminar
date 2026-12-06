using Laminar.Contracts.Base.ActionSystem;

namespace Laminar.Implementation.Base.ActionSystem;

public class CompoundAction(IEnumerable<IUserAction> actions) : IUserAction
{
    private readonly List<IUserAction> _actions = [.. actions];
    
    public CompoundAction(params IUserAction[] actions) : this((IEnumerable<IUserAction>)actions)
    {
    }

    public IReadOnlyList<IUserAction> Actions => _actions;
    
    public async Task<IUserActionExecutionOutcome> Execute(IActionContext context)
    {
        var executedUndoActions = new Stack<IUserAction>();

        foreach (var userAction in _actions)
        {
            var result = await userAction.Execute(context);

            if (result is not UserActionSuccess success)
            {
                while (executedUndoActions.Count > 0)
                {
                    await executedUndoActions.Pop().Execute(context);
                }

                return result;
            }

            executedUndoActions.Push(success.InverseAction);
        }

        return IUserActionExecutionOutcome.Success(new CompoundAction(executedUndoActions));
    }
}