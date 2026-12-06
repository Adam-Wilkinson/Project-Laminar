using Laminar.Contracts.Base.ActionSystem;

namespace Laminar.Implementation.Base.ActionSystem;

public class UserActionResolver(IEnumerable<IUserActionErrorResolver> errorResolvers) : IUserActionResolver
{
    private readonly List<IUserActionErrorResolver> _errorResolvers = [.. errorResolvers];

    public async Task<IUserActionExecutionOutcome> Resolve(IUserAction action, IActionContext context)
    {
        IUserActionExecutionOutcome executionOutcome;
        try
        {
            executionOutcome = await action.Execute(context);
        }
        catch (Exception ex)
        {
            return IUserActionExecutionOutcome.Error(ex);
        }

        if (executionOutcome is UserActionSuccess success) return success;

        if (executionOutcome is UserActionAlternative { AlternativeAction: { } alternative })
        {
            return await Resolve(alternative, context);
        }

        if (executionOutcome is IResolvableError resolvable)
        {
            switch (await _errorResolvers.TryResolve(resolvable))
            {
                case AlternativeActionFound foundAlternative:
                    executionOutcome = await Resolve(foundAlternative.AlternativeAction, context);
                    break;
                case UserActionCancelledResolution:
                    resolvable.OnCancelled?.Invoke();
                    executionOutcome = IUserActionExecutionOutcome.Cancelled();
                    break;
                case UserActionUnresolved:
                    executionOutcome = IUserActionExecutionOutcome.Error(resolvable.Exception);
                    break;
            }
        }

        return executionOutcome;
    }
}