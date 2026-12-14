namespace Laminar.Contracts.Base.ActionSystem;

public interface IActionContext
{
    public T? TryGetRegisteredDependency<T>();
    
    public IEnumerable<IUserActionDataRetriever> DataRetrievers { get; }
}