namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionErrorResolver
{
    public Task<IUserActionErrorResolution> TryResolve(IResolvableError error);
}

public static class UserActionErrorResolverExtensions
{
    public static async Task<IUserActionErrorResolution> TryResolve(
        this IEnumerable<IUserActionErrorResolver> resolvers,
        IResolvableError resolvable)
    {
        foreach (var errorResolver in resolvers)
        {
            var resolution = await errorResolver.TryResolve(resolvable);
            switch (resolution)
            {
                case UserActionUnresolved:
                    continue;
                default:
                    return resolution;
            }
        }
        
        return new UserActionUnresolved();
    }
}