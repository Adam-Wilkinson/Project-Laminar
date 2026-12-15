using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Base.ActionSystem;

internal class UserActionScope(
    IEnumerable<IUserActionDataRetriever> dataRetrievers,
    IUserActionChainSimplifier chainSimplifier,
    IExceptionHandler exceptionHandler,
    IServiceProvider serviceProvider,
    ILogger<UserActionScope> logger)
    : IUserActionScope, IUserActionSessionHost
{
    private readonly ActionHistory _history = new(logger);
    private readonly List<IUserActionSimplifier> _simplifiers = [];
    private readonly List<UserActionScope> _children = [];
    private readonly ILogger<ActionHistoryEvent> _eventLogger = serviceProvider.GetRequiredService<ILogger<ActionHistoryEvent>>();
    
    private readonly ActionContext _context = new([.. dataRetrievers]);
    
    public IUserActionScope CreateChild(params IUserActionSimplifier[] childSimplifiers)
    {
         var newChild = ActivatorUtilities.CreateInstance<UserActionScope>(serviceProvider);
         newChild._context.AttachToParent(_context);
         newChild._simplifiers.AddRange(_simplifiers);
         _children.Add(newChild);
         return newChild;
    }

    public void AddSimplifier(IUserActionSimplifier simplifier)
    {
        _simplifiers.Add(simplifier);
        foreach (var child in _children)
        {
            child.AddSimplifier(simplifier);
        }
    }
    
    public IUserActionScope AddContextDependency<T>(T dependency) where T : notnull
    {
        if (!_context.RegisterDependency(dependency))
        {
            logger.LogError(new InvalidOperationException("Failed to add context dependency"), 
                "Failed to add context dependency {Dependency}", dependency);
        }

        return this;
    }

    public Task<UserActionResult> ExecuteAction(IUserAction action) 
        => NotifyIfError(new ActionHistoryEvent(action, _context, ActionHistoryTraversalType.Redo,
            [_history, .._children.Select(x => x._history)], _eventLogger)
            .Traverse(ActionHistoryTraversalType.Redo));

    public Task<UserActionResult> Undo() 
        => NotifyIfError(_history.ExecuteNextValid(ActionHistoryTraversalType.Undo));

    public Task<UserActionResult> Redo() 
        => NotifyIfError(_history.ExecuteNextValid(ActionHistoryTraversalType.Redo));

    public IUserActionSession BeginSession() => new UserActionSession(this, _context);

    public void Simplify(List<IUserAction> actions) => chainSimplifier.Simplify(actions, _simplifiers, _context);

    public void RegisterUndoAction(IUserAction action)
        => _ = new ActionHistoryEvent(action, _context, ActionHistoryTraversalType.Undo,
            [_history, .._children.Select(x => x._history)], _eventLogger);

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
        private IActionContext? _parentContext;
        private readonly Dictionary<Type, object> _registeredDependencies = [];
        
        public IEnumerable<IUserActionDataRetriever> DataRetrievers => dataRetrievers;

        public void AttachToParent(IActionContext parent)
        {
            _parentContext = parent;
        }
        
        public T? TryGetRegisteredDependency<T>()
        {
            if (_registeredDependencies.TryGetValue(typeof(T), out var result))
            {
                return (T)result;
            }

            if (_parentContext is not null && _parentContext.TryGetRegisteredDependency<T>() is { } parentResult)
            {
                return parentResult;
            }
            
            return default;
        }

        public bool RegisterDependency<T>(T dependency) where T : notnull
        {
            return _registeredDependencies.TryAdd(typeof(T), dependency);
        }
    }
}