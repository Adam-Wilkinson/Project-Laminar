using Laminar.Contracts.Base.ActionSystem;

namespace Laminar.Contracts.Storage.FileExplorer;

public interface IDeleteActionOverride
{
    public IUserAction DeleteUserAction { get; }
}