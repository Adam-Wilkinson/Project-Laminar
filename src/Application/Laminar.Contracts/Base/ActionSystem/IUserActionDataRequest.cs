using Laminar.Domain.Enums;

namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionDataRequest
{
    public DataRequestType DataRequestType { get; }
}

public class UserActionDataRequest<T>(DataRequestType type) : IUserActionDataRequest
{
    public DataRequestType DataRequestType { get; } = type;
}