namespace Laminar.Domain.Exceptions;

public class ActionDependencyNotFoundException(Type requiredDependency, object action) : Exception($"The dependency {requiredDependency} need to execute the action {action} was not found")
{
    public Type RequiredDependency => requiredDependency;

    public object Action => action;
}