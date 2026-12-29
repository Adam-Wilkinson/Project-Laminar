namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionExecutionOutcome
{
    public static IUserActionExecutionOutcome Success(IUserAction inverse) => new UserActionSuccess(inverse);
    
    public static IUserActionExecutionOutcome Success<T>(T returnValue, IUserAction inverseAction) => new UserActionSuccess<T>(returnValue, inverseAction);
    
    public static IUserActionExecutionOutcome Ineffectual() => new UserActionIneffectual();
    
    public static IUserActionExecutionOutcome Error(Exception exception) =>  new UserActionError(exception);
}

public record UserActionSuccess<T>(T ReturnValue, IUserAction InverseAction) : UserActionSuccess(InverseAction)
{
    public override UserActionResult ToActionResult() => new UserActionValueResult<T>(ReturnValue);
}

public record UserActionSuccess(IUserAction InverseAction) : IUserActionExecutionOutcome
{
    public virtual UserActionResult ToActionResult() => UserActionResult.Success();
}

public record UserActionIneffectual : IUserActionExecutionOutcome;

public record UserActionError(Exception Exception) : IUserActionExecutionOutcome;