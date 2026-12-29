using Laminar.Contracts.Base.ActionSystem;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Base.ActionSystem;

internal sealed class ActionHistoryEventParticipant
{
    private readonly ActionHistory _history;

    private ActionHistoryEvent? _redoTarget;
    private ActionHistoryEvent? _undoTarget;
    private readonly ILogger _logger;

    public ActionHistoryEventParticipant(
        ActionHistory history, 
        ActionHistoryEvent originalEvent, 
        ActionHistoryTraversalType firstTraversalType,
        ILogger logger)
    {
        _history = history;
        _redoTarget = originalEvent;
        _undoTarget = originalEvent;
        _logger = logger;

        if (firstTraversalType == ActionHistoryTraversalType.Undo)
        {
            _history.InsertCompletedEvent(originalEvent);
            _undoTarget = originalEvent;
            _redoTarget = null;
        }
        else if (firstTraversalType == ActionHistoryTraversalType.Redo)
        {
            _history.AddEventAfterCursor(originalEvent);
            _undoTarget = null;
            _redoTarget = originalEvent;
        }
    }

    public Task<UserActionResult> Traverse(ActionHistoryTraversalType traversalType, bool executeFinalAction) => traversalType.Direction switch
    {
        HistoryTraversalDirection.Forwards => TraverseForwards(executeFinalAction),
        HistoryTraversalDirection.Backwards => TraverseBackwards(executeFinalAction),
        _ => throw new ArgumentOutOfRangeException(nameof(traversalType), traversalType, null)
    };
    
    private Task<UserActionResult> TraverseForwards(bool executeFinalAction)
    {
        if (_redoTarget is not { } redoTargetEvent)
        {
            return Task.FromResult(UserActionResult.Error(new InvalidOperationException("Action history participant traversed forwards twice")));
        }

        _redoTarget = null;
        _undoTarget = _history.GetNext(ActionHistoryTraversalType.Redo) ?? 
                      throw new InvalidOperationException("Participating history is not positioned before its participating event");
        return _history.MovePastEvent(ActionHistoryTraversalType.Redo, redoTargetEvent, executeFinalAction, _logger);
    }

    private Task<UserActionResult> TraverseBackwards(bool executeFinalAction)
    {
        if (_undoTarget is not { } undoTargetEvent)
        {
            return Task.FromResult(UserActionResult.Error(new InvalidOperationException("Action history participant traversed backwards twice")));
        }

        _redoTarget = _history.GetNext(ActionHistoryTraversalType.Undo) ?? 
                      throw new InvalidOperationException("Participating history is not positioned after its participating event");;
        _undoTarget = null;
        return _history.MovePastEvent(ActionHistoryTraversalType.Undo, undoTargetEvent, executeFinalAction, _logger);
    }
}