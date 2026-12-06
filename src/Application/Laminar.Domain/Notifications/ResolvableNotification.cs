namespace Laminar.Domain.Notifications;

public class ResolvableNotification<TData, TParameter>(Func<TParameter, Task> resolve) 
    : ResolvableNotification<TParameter>(resolve), IResolvableNotification<TData, TParameter>
{
    public required TData Data { get; init; }
}

public class ResolvableNotification<T>(Func<T, Task> resolve) 
    : Notification, IResolvableNotification<T>
{
    public Task Resolve(T parameter) => resolve(parameter);
}

public interface IResolvableNotification<out TData, in TParameter> : IResolvableNotification<TParameter>
{
    public TData Data { get; }
}

public interface IResolvableNotification<in T> : INotification
{
    public Task Resolve(T parameter);
}