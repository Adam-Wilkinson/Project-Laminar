using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Base.ActionSystem;

internal class UserActionScope(
    IUserActionResolver resolver,
    IEnumerable<IUserActionDataRetriever> dataRetrievers,
    IUserActionChainSimplifier chainSimplifier,
    IExceptionHandler exceptionHandler,
    IServiceProvider serviceProvider)
    : IUserActionScope, IUserActionSessionHost
{
    private readonly ActionHistory _history = new(resolver);
    private readonly List<IUserActionSimplifier> _simplifiers = [];
    private readonly List<UserActionScope> _children = [];

    private readonly ActionContext _context = new([.. dataRetrievers]);
    
    public IUserActionScope CreateChild(params IUserActionSimplifier[] childSimplifiers)
    {
         var newChild = ActivatorUtilities.CreateInstance<UserActionScope>(serviceProvider, (object)childSimplifiers);
         _children.Add(newChild);
         return newChild;
    }

    public void AddSimplifier(IUserActionSimplifier simplifier) => _simplifiers.Add(simplifier);
    
    public IUserActionScope AddContextDependency<T>(T dependency) where T : notnull
    {
        if (!_context.RegisterDependency(dependency))
        {
            serviceProvider.GetRequiredService<ILogger<UserActionScope>>().LogError(
                new InvalidOperationException("Failed to add context dependency"),
                "Failed to add context dependency {Dependency}", dependency);
        }

        foreach (var child in _children)
        {
            child.AddContextDependency(dependency);
        }

        return this;
    }

    public Task<UserActionResult> ExecuteAction(IUserAction action)
    {
        _history.AddEventAfterCursor(new ActionHistoryEvent(action, _context, ActionHistoryTraversalType.Redo,
            _children.Select(x => x._history)));
        return NotifyIfError(_history.ShiftCursor(ActionHistoryTraversalType.Redo));
    }

    public Task<UserActionResult> Undo() 
        => NotifyIfError(_history.ExecuteNextValid(ActionHistoryTraversalType.Undo));

    public Task<UserActionResult> Redo() 
        => NotifyIfError(_history.ExecuteNextValid(ActionHistoryTraversalType.Redo));

    public IUserActionSession BeginSession() => new UserActionSession(this, resolver, _context);

    public void Simplify(List<IUserAction> actions) => chainSimplifier.Simplify(actions, _simplifiers);

    public void RegisterUndoAction(IUserAction action)
        => _history.RegisterCompletedEvent(new ActionHistoryEvent(action, _context, ActionHistoryTraversalType.Undo,
            _children.Select(x => x._history)));

    private async Task<UserActionResult> NotifyIfError(Task<UserActionResult> resultTask)
    {
        var result = await resultTask;
        if (!result.Succeeded)
        {
            await exceptionHandler.OnExceptionsAsync(result.Exceptions);
        }
        
        return result;
    }
    
    private class ActionContext(IEnumerable<IUserActionDataRetriever> dataRetrievers) : IActionContext
    {
        private readonly Dictionary<Type, object> _registeredDependencies = [];
        
        public IEnumerable<IUserActionDataRetriever> DataRetrievers => dataRetrievers;
        
        public T? TryGetRegisteredDependencies<T>()
        {
            if (_registeredDependencies.TryGetValue(typeof(T), out var result))
            {
                return (T)result;
            }

            return default;
        }

        public bool RegisterDependency<T>(T dependency) where T : notnull
        {
            return _registeredDependencies.TryAdd(typeof(T), dependency);
        }
    }
}