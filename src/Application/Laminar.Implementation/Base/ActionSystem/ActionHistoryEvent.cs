using Laminar.Contracts.Base.ActionSystem;

namespace Laminar.Implementation.Base.ActionSystem;

internal sealed class ActionHistoryEvent
{
    private readonly IActionContext _context;
    private readonly IReadOnlyList<ActionHistoryEventParticipant> _participants;
    
    private IUserAction _nextAction;
    private ActionHistoryTraversalType _nextExpectedTraversalType;

    public ActionHistoryEvent(IUserAction originalAction,
        IActionContext context,
        ActionHistoryTraversalType firstTraversalType,
        IEnumerable<ActionHistory> participants)
    {
        _participants = [.. participants.Select(x => new ActionHistoryEventParticipant(x, this, firstTraversalType))];
        _nextAction = originalAction;
        _nextExpectedTraversalType = firstTraversalType;
        _context = context;
    }

    public bool IsExecutable { get; private set; } = true;
    
    public async Task<UserActionResult> Traverse(ActionHistoryTraversalType type)
    {
        if (!IsExecutable)
        {
            return UserActionResult.Success();
        }
        
        if (type != _nextExpectedTraversalType)
        {
            throw new InvalidOperationException($"This event is not expected to be executed in the direction {type}");
        }
        
        // I think not executing the action in the participants means that when the action fails, all the cursors already moved. I'm still not sure why IsExecutable isn't false though 
        
        var progressThroughParticipants = 0;
        var rollingResult = UserActionResult.Success();
        foreach (var participant in _participants)
        {
            rollingResult.Merge(await participant.Traverse(type, false));
            if (!rollingResult.Succeeded)
            {
                break;
            }
            
            progressThroughParticipants++;
        }

        if (rollingResult.Succeeded)
        {
            var actionOutcome = await _nextAction.Execute(_context);
            switch (actionOutcome)
            {
                case UserActionSuccess success:
                    _nextAction = success.InverseAction;
                    _nextExpectedTraversalType = type.Reverse;
                    return success.ToActionResult().Merge(rollingResult);
                case UserActionError error:
                    rollingResult.Merge(UserActionResult.Error(error.Exception));
                    IsExecutable = false;
                    break;
                case UserActionIneffectual:
                    IsExecutable = false;
                    return UserActionResult.Success();
                default:
                    IsExecutable = false;
                    rollingResult.Merge(UserActionResult.Error(new InvalidOperationException($"Invalid resolved action outcome: {actionOutcome}")));
                    break;
            }
        }
        
        // ERROR: Restore
        IsExecutable = false;
        for (var i = 0; i < progressThroughParticipants; i++)
        {
            rollingResult.Merge(await _participants[i].Traverse(type.Reverse, true));
        }

        return rollingResult;
    }
}