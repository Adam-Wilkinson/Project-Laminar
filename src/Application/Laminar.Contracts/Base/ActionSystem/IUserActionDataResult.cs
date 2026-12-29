namespace Laminar.Contracts.Base.ActionSystem;

public interface IUserActionDataResult;

public class DataRequestCancelled : IUserActionDataResult;

public record DataRequestSucceeded<T>(T Data) : IUserActionDataResult;

public class DataRequestUnresolved : IUserActionDataResult;