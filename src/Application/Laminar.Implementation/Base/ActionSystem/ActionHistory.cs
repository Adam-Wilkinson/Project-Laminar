using Laminar.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Base.ActionSystem;

internal partial class ActionHistory(ILogger logger)
{
    private readonly List<ActionHistoryEvent> _events = [];
    
    public int CursorPosition { get; private set; }

    public int EventCount => _events.Count;

    public void AddEventAfterCursor(ActionHistoryEvent newEvent) => _events.Insert(CursorPosition, newEvent);

    public IncrementalIdentifier<ActionHistory> Id { get; } = IncrementalIdentifier.Next<ActionHistory>();

    public ActionHistoryEvent? GetNext(ActionHistoryTraversalType traversalType) => traversalType.Direction switch
    {
        HistoryTraversalDirection.Forwards => CursorPosition < _events.Count ? _events[CursorPosition] : null,
        HistoryTraversalDirection.Backwards => CursorPosition > 0 ? _events[CursorPosition - 1] : null,
        _ => throw new ArgumentOutOfRangeException(nameof(traversalType), traversalType, null)
    };
    
    public void ShiftCursor(ActionHistoryTraversalType traversalType)
    {
        CursorPosition += traversalType.Increment;
        LogCursorMove(Id, traversalType, CursorPosition, EventCount);
    }

    public void InsertCompletedEvent(ActionHistoryEvent historyEvent)
    {
        _events.Insert(CursorPosition, historyEvent);
        ShiftCursor(ActionHistoryTraversalType.Redo);
    }

    [LoggerMessage(LogLevel.Trace, "Action history {Id}: Shifted cursor in {Direction} direction, to {Position}/{EventCount}")]
    partial void LogCursorMove(IncrementalIdentifier<ActionHistory> id, ActionHistoryTraversalType direction, int position, int eventCount);
}