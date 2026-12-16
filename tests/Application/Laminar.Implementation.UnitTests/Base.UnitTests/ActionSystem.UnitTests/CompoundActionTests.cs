using Laminar.Contracts.Base.ActionSystem;
using Laminar.Implementation.Base.ActionSystem;

namespace Laminar.Implementation.UnitTests.Base.UnitTests.ActionSystem.UnitTests;

public class CompoundActionTests
{
    private static IActionContext _sharedContext = Substitute.For<IActionContext>();
    
    public class Execute
    {
        [Fact]
        public async Task ShouldExecuteAllActions()
        {
            var inverse1 = Substitute.For<IUserAction>();
            var inverse2 = Substitute.For<IUserAction>();
            var action1 = Substitute.For<IUserAction>();
            var action2 = Substitute.For<IUserAction>();
            action1.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse1)));
            action2.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse2)));

            var sut = new CompoundAction(action1, action2);

            await sut.Execute(_sharedContext);
            await action1.Received(1).Execute(_sharedContext);
            await action2.Received(1).Execute(_sharedContext);
        }

        [Fact]
        public async Task ShouldReturnCompoundInverseActionOnSuccess()
        {
            var inverse1 = Substitute.For<IUserAction>();
            var inverse2 = Substitute.For<IUserAction>();
            var action1 = Substitute.For<IUserAction>();
            var action2 = Substitute.For<IUserAction>();
            action1.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse1)));
            action2.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse2)));

            var sut = new CompoundAction(action1, action2);
            var result = await sut.Execute(_sharedContext);
            var success = result.Should().BeOfType<UserActionSuccess>().Subject;
            success.InverseAction.Should().BeOfType<CompoundAction>();
            var compoundInverse = (CompoundAction)success.InverseAction;

            compoundInverse.Actions.Should().ContainInOrder(inverse2, inverse1);
        }

        [Fact]
        public async Task ShouldUndoPreviouslyExecutedActionsWhenActionFails()
        {
            var inverse1 = Substitute.For<IUserAction>();
            inverse1.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(Substitute.For<IUserAction>())));
            var action1 = Substitute.For<IUserAction>();
            var action2 = Substitute.For<IUserAction>();
            action1.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse1)));
            var failure = IUserActionExecutionOutcome.Ineffectual();

            action2.Execute(_sharedContext).Returns(Task.FromResult(failure));
            var sut = new CompoundAction(action1, action2);
            var result = await sut.Execute(_sharedContext);
            result.Should().BeSameAs(failure);

            await inverse1.Received(1).Execute(_sharedContext);
        }

        [Fact]
        public async Task ShouldUndoActionsInReverseOrderWhenMultipleActionsExecuted()
        {
            var inverse1 = Substitute.For<IUserAction>();
            var inverse2 = Substitute.For<IUserAction>();
            
            var undoOrder = new List<int>();
            inverse1.Execute(_sharedContext).Returns(_ =>
            {
                undoOrder.Add(1);
                return Task.FromResult(IUserActionExecutionOutcome.Success(Substitute.For<IUserAction>()));
            });
            inverse2.Execute(_sharedContext).Returns(_ =>
            {
                undoOrder.Add(2);
                return Task.FromResult(IUserActionExecutionOutcome.Success(Substitute.For<IUserAction>()));
            });

            var action1 = Substitute.For<IUserAction>();
            var action2 = Substitute.For<IUserAction>();
            var action3 = Substitute.For<IUserAction>();
            action1.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse1)));
            action2.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Success(inverse2)));
            action3.Execute(_sharedContext).Returns(Task.FromResult(IUserActionExecutionOutcome.Ineffectual()));

            var sut = new CompoundAction(action1, action2, action3);

            await sut.Execute(_sharedContext);

            undoOrder.Should().Equal(2, 1);
        }
    }
}