namespace Laminar.Implementation.Base.ActionSystem;

internal sealed class ActionHistoryTraversalType
{
    private readonly string _asString;
    
    static ActionHistoryTraversalType()
    {
        Undo = new ActionHistoryTraversalType(-1, null!, HistoryTraversalDirection.Backwards, "Undo");
        Redo = new ActionHistoryTraversalType(+1, Undo, HistoryTraversalDirection.Forwards, "Redo");
        Undo.Reverse = Redo;
    }
    
    public static ActionHistoryTraversalType Undo { get; }

    public static ActionHistoryTraversalType Redo { get; }

    private ActionHistoryTraversalType(int increment, ActionHistoryTraversalType reverse, HistoryTraversalDirection direction, string asString)
    {
        Reverse = reverse;
        Increment = increment;
        Direction = direction;
        _asString = asString;
    }
    
    public int Increment { get; }

    public ActionHistoryTraversalType Reverse { get; private set; }

    public HistoryTraversalDirection Direction { get; }

    
    public override string ToString() => _asString;
}

internal enum HistoryTraversalDirection
{
    Forwards,
    Backwards
}