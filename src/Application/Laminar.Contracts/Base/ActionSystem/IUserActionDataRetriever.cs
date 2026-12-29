namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionDataRetriever
{
    public Task<IUserActionDataResult> GetData(IUserActionDataRequest request);
}

public static class UserActionDataRetrieverExtensions
{
    public static async Task<IUserActionDataResult> GetData(this IEnumerable<IUserActionDataRetriever> retrievers,
        IUserActionDataRequest request)
    {
        foreach (var retriever in retrievers)
        {
            var result = await retriever.GetData(request);
            if (result is not DataRequestUnresolved)
            {
                return result;
            }
        }

        return new DataRequestUnresolved();
    }
}