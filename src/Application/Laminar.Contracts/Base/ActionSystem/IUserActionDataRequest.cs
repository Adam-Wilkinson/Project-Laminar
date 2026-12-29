namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionDataRequest
{
    public Exception Exception { get; }
}

public class UserActionDataRequest<T>(Exception exception) : IUserActionDataRequest
{
    public Exception Exception { get; } = exception;
}