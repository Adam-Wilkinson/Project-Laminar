using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Implementation.Base.ActionSystem;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.UnitTests.Base.UnitTests.ActionSystem.UnitTests;

public class UserActionScopeTests
{
    public class ExecuteAction
    {
        [Fact]
        public async Task ShouldExecuteAction()
        {
            var action = Substitute.For<IUserAction>();
            var inverse = Substitute.For<IUserAction>();
            action.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(inverse));

            var sut = CreateScope();
            await sut.ExecuteAction(action);

            await action.Received(1).Execute(Arg.Any<IActionContext>());
        }

        [Fact]
        public async Task ShouldRegisterInverseActionWhenSuccessful()
        {
            var inverse = Substitute.For<IUserAction>();
            var action = Substitute.For<IUserAction>();
            action.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(inverse));
            inverse.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(action));
            var sut = CreateScope();

            await sut.ExecuteAction(action);
            await sut.Undo();

            await inverse.Received(1).Execute(Arg.Any<IActionContext>());
        }
    }

    public class Undo
    {
        [Fact]
        public async Task ShouldReturnSuccessWhenUndoListEmpty()
        {
            var sut = CreateScope();

            var result = await sut.Undo();

            result.Succeeded.Should().BeTrue();
        }

        [Fact]
        public async Task ShouldExecuteLastUndoAction()
        {
            var undoAction = Substitute.For<IUserAction>();
            var inverse = Substitute.For<IUserAction>();
            undoAction.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(inverse));
            var sut = CreateScope();

            sut.RegisterUndoAction(undoAction);
            await sut.Undo();

            await undoAction.Received(1).Execute(Arg.Any<IActionContext>());
        }

        [Fact]
        public async Task ShouldRegisterRedoActionWhenUndoSucceeds()
        {
            var redoAction = Substitute.For<IUserAction>();
            var undoAction = Substitute.For<IUserAction>();
            undoAction.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(redoAction));
            redoAction.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(undoAction));
            var sut = CreateScope();

            sut.RegisterUndoAction(undoAction);
            await sut.Undo();
            await sut.Redo();

            await redoAction.Received(1).Execute(Arg.Any<IActionContext>());
        }
    }

    public class Redo
    {
        [Fact]
        public async Task ShouldSucceedWhenRedoListEmpty()
        {
            var sut = CreateScope();

            var result = await sut.Redo();

            result.Succeeded.Should().BeTrue();
        }

        [Fact]
        public async Task ShouldRegisterUndoActionWhenRedoSucceeds()
        {
            var undo = Substitute.For<IUserAction>();
            var redo = Substitute.For<IUserAction>();
            undo.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(redo));
            redo.Execute(Arg.Any<IActionContext>()).Returns(IUserActionExecutionOutcome.Success(undo));
            var sut = CreateScope();
            sut.RegisterUndoAction(undo);

            await sut.Undo();
            await sut.Redo();
            await sut.Undo();

            await undo.Received(2).Execute(Arg.Any<IActionContext>());
        }
    }

    private static UserActionScope CreateScope(
        IEnumerable<IUserActionDataRetriever>? dataRetrievers = null,
        IExceptionHandler? exceptionHandler = null,
        IUserActionChainSimplifier? chainSimplifier = null)
    {
        return new UserActionScope(
            dataRetrievers ?? [],
            chainSimplifier ?? Substitute.For<IUserActionChainSimplifier>(),
            exceptionHandler ?? Substitute.For<IExceptionHandler>(),
            Substitute.For<IServiceProvider>(),
            Substitute.For<ILogger<UserActionScope>>());
    }
}