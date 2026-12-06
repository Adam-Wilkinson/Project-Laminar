namespace Laminar.Contracts.Base.ActionSystem;

public interface IActionContext
{
    public T? TryGetRegisteredDependencies<T>();
    
    public IEnumerable<IUserActionDataRetriever> DataRetrievers { get; }
}