using Laminar.Contracts.Base.ActionSystem;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.UnitTests.Base.UnitTests.ActionSystem.UnitTests;

public class UserActionSessionTests
{
    public class ExecuteAction
    {
        [Fact]
        public async Task ShouldStoreInverseActionOnSuccess()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var inverse = Substitute.For<IUserAction>();
            var action = Substitute.For<IUserAction>();
            var context = Substitute.For<IActionContext>();
            var success = IUserActionExecutionOutcome.Success(inverse);

            action.Execute(context).Returns(success);

            var session = new UserActionSession(owner, context);

            await session.ExecuteAction(action);
            await session.Reset();

            await inverse.Received(1).Execute(context);
        }

        [Fact]
        public async Task ShouldNotStoreInverseWhenActionFails()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var action = Substitute.For<IUserAction>();
            var context = Substitute.For<IActionContext>();
            action.Execute(context).Returns(IUserActionExecutionOutcome.Ineffectual());
            var session = new UserActionSession(owner, context);

            await session.ExecuteAction(action);
            await session.Reset();

            session.Dispose();
            owner.DidNotReceive().RegisterUndoAction(Arg.Any<IUserAction>());
        }
    }

    public class Reset
    {
        [Fact]
        public async Task ShouldReplayUndoActionsInLifoOrder()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var actionOne = Substitute.For<IUserAction>();
            var actionTwo = Substitute.For<IUserAction>();
            var undoOne = Substitute.For<IUserAction>();
            var undoTwo = Substitute.For<IUserAction>();
            var context = Substitute.For<IActionContext>();
            actionOne.Execute(context).Returns(IUserActionExecutionOutcome.Success(undoOne));
            actionTwo.Execute(context).Returns(IUserActionExecutionOutcome.Success(undoTwo));
            var session = new UserActionSession(owner, context);
            
            await session.ExecuteAction(actionOne);
            await session.ExecuteAction(actionTwo);

            await session.Reset();

            Received.InOrder(async () =>
            {
                await undoTwo.Execute(context);
                await undoOne.Execute(context);
            });
        }

        [Fact]
        public async Task ShouldDoNothingWhenNoUndoActions()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var context = Substitute.For<IActionContext>();
            var session = new UserActionSession(owner, context);

            await session.Reset();

            owner.DidNotReceive().RegisterUndoAction(Arg.Any<IUserAction>());
        }
    }

    public class Dispose
    {
        [Fact]
        public async Task ShouldRegisterCompoundUndoActionWhenStackNotEmpty()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var actionOne = Substitute.For<IUserAction>();
            var actionTwo = Substitute.For<IUserAction>();
            var undoOne = Substitute.For<IUserAction>();
            var undoTwo = Substitute.For<IUserAction>();
            var context = Substitute.For<IActionContext>();
            actionOne.Execute(context).Returns(IUserActionExecutionOutcome.Success(undoOne));
            actionTwo.Execute(context).Returns(IUserActionExecutionOutcome.Success(undoTwo));
            var session = new UserActionSession(owner, context);

            await session.ExecuteAction(actionOne);
            await session.ExecuteAction(actionTwo);

            session.Dispose();

            owner.Received(1).Simplify(Arg.Any<List<IUserAction>>());
            owner.Received(1).RegisterUndoAction(Arg.Is<IUserAction>(a => a is CompoundAction));
        }

        [Fact]
        public void ShouldNotRegisterUndoActionWhenStackEmpty()
        {
            var owner = Substitute.For<IUserActionSessionHost>();
            var context = Substitute.For<IActionContext>();
            var session = new UserActionSession(owner, context);

            session.Dispose();

            owner.DidNotReceive().RegisterUndoAction(Arg.Any<IUserAction>());
        }
    }
}