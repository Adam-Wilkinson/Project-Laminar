using Laminar.Contracts.Base.ActionSystem;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Base.ActionSystem;

internal sealed partial class ActionHistoryEvent
{
    private readonly IActionContext _context;
    private readonly IReadOnlyList<ActionHistoryEventParticipant> _participants;
    private readonly ILogger _logger;
    
    private IUserAction _nextAction;
    private ActionHistoryTraversalType _nextExpectedTraversalType;

    public ActionHistoryEvent(IUserAction originalAction,
        IActionContext context,
        ActionHistoryTraversalType firstTraversalType,
        IEnumerable<ActionHistory> participants,
        ILogger logger)
    {
        _participants = [.. participants.Select(x => new ActionHistoryEventParticipant(x, this, firstTraversalType, logger))];
        _nextAction = originalAction;
        _nextExpectedTraversalType = firstTraversalType;
        _context = context;
        _logger = logger;
    }

    public bool IsExecutable { get; private set; } = true;
    
    public async Task<UserActionResult> Traverse(ActionHistoryTraversalType type)
    {
        LogTraversal(type, _nextAction, _nextExpectedTraversalType);
        
        if (!IsExecutable)
        {
            _logger.LogTrace("Event is not executable, skipping as a success");
            return UserActionResult.Success();
        }
        
        if (type != _nextExpectedTraversalType)
        {
            throw new InvalidOperationException($"This event is not expected to be executed in the direction {type}");
        }
        
        var progressThroughParticipants = 0;
        var rollingResult = UserActionResult.Success();
        LogBeforeMovingParticipants(_participants.Count);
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
            IUserActionExecutionOutcome actionOutcome;
            try
            {
                actionOutcome = await _nextAction.Execute(_context);
            }
            catch (Exception ex)
            {
                actionOutcome = IUserActionExecutionOutcome.Error(ex);
            }
            
            switch (actionOutcome)
            {
                case UserActionSuccess success:
                    LogSuccessfulAction(_nextAction);
                    _nextAction = success.InverseAction;
                    _nextExpectedTraversalType = type.Reverse;
                    return success.ToActionResult().Merge(rollingResult);
                case UserActionError error:
                    _logger.LogError(error.Exception, "Error completing action {NextAction}", _nextAction);
                    rollingResult.Merge(UserActionResult.Error(error.Exception));
                    IsExecutable = false;
                    break;
                case UserActionIneffectual:
                    _logger.LogWarning("Action {NextAction} no longer has any effects, marking it as not executable", _nextAction);
                    IsExecutable = false;
                    return UserActionResult.Success();
                default:
                    _logger.LogWarning("Action {NextAction} had an unknown outcome, marking it as not executable", _nextAction);
                    IsExecutable = false;
                    rollingResult.Merge(UserActionResult.Error(new InvalidOperationException($"Invalid resolved action outcome: {actionOutcome}")));
                    break;
            }
        }
        
        // ERROR: Restore
        LogErrorTraversingAction(_nextAction);
        IsExecutable = false;
        for (var i = 0; i < progressThroughParticipants; i++)
        {
            rollingResult.Merge(await _participants[i].Traverse(type.Reverse, true));
        }

        return rollingResult;
    }

    [LoggerMessage(LogLevel.Trace, "{TraverseType} Event traversal. Next action: {NextAction} expected to be traversed {ExpectedTraverse}")]
    partial void LogTraversal(ActionHistoryTraversalType traverseType, IUserAction nextAction, ActionHistoryTraversalType expectedTraverse);

    [LoggerMessage(LogLevel.Trace, "Moving the cursors on the {ParticipantCount} participants...")]
    partial void LogBeforeMovingParticipants(int participantCount);

    [LoggerMessage(LogLevel.Trace, "An error occured while traversing action {NextAction}: Unrolling all participants")]
    partial void LogErrorTraversingAction(IUserAction nextAction);

    [LoggerMessage(LogLevel.Trace, "Action {NextAction} completed successfully")]
    partial void LogSuccessfulAction(IUserAction nextAction);
}