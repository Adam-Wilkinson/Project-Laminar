using System.ComponentModel;
using Laminar.PluginFramework.UserInterface;
using Laminar.PluginFramework.UserInterface.UserInterfaceDefinitions;
using InterfacePersistenceBehaviour = Laminar.PluginFramework.UserInterface.PersistenceBehaviour;

namespace Laminar.PluginFramework.Core.UnitTests.UserInterface.UnitTests;

public static class InterfaceDataTests
{
    private const string InitialValue = "Initial";
    private const string UpdatedValue = "Updated";
    private const string Name = "Test";

    public class Constructor
    {
        [Fact]
        public void ShouldInitializeWithDefaultValues()
        {
            var sut = Create();
            sut.Should().NotBeNull();
            sut.Definition.Should().BeOfType<TestDefinition>();
            sut.IsUserEditable.Should().BeFalse();
            sut.PersistenceBehaviour.Should().Be(InterfacePersistenceBehaviour.WhenUserEditable);
        }
    }

    public class Value
    {
        [Fact]
        public void ShouldAllowInitialAssignmentWhenNotUserEditable()
        {
            var sut = Create();
            sut.Value.Should().Be(InitialValue);
        }

        [Fact]
        public void ShouldNotRaisePropertyChangedWhenInitiallyAssigned()
        {
            var notifications = new List<string?>();
            Create(onPropertyChanged: (_, e) => notifications.Add(e.PropertyName));
            notifications.Should().BeEmpty();
        }

        [Fact]
        public void ShouldThrowWhenUpdatedAndNotUserEditable()
        {
            var sut = Create();
            var action = () => sut.Value = UpdatedValue;
            action.Should().Throw<InvalidOperationException>().WithMessage("This value is not user editable");
            sut.Value.Should().Be(InitialValue);
        }

        [Fact]
        public void ShouldUpdateAndRaisePropertyChangedWhenUserEditable()
        {
            var notifications = new List<string?>();
            var sut = Create(
                isUserEditable: true,
                onPropertyChanged: (_, e) => notifications.Add(e.PropertyName));
            sut.Value = UpdatedValue;
            sut.Value.Should().Be(UpdatedValue);
            notifications.Should()
                .Equal(nameof(sut.Value), nameof(IPersistenceOverrideInterfaceData<>.PersistentValue));
        }

        [Fact]
        public void ShouldNotRaisePropertyChangedWhenAssignedSameValue()
        {
            var notificationCount = 0;
            var sut = Create(
                isUserEditable: true,
                onPropertyChanged: (_, _) => notificationCount++);
            sut.Value = InitialValue;
            notificationCount.Should().Be(0);
        }
        
        [Fact]
        public void ShouldThrowWhenUpdatedToSameValueAndNotUserEditable()
        {
            var sut = Create();

            var action = () => sut.Value = InitialValue;

            action.Should().Throw<InvalidOperationException>();
        }
    }

    public class SetValue
    {
        [Fact]
        public void ShouldUpdateValueRegardlessOfUserEditability()
        {
            var notifications = new List<string?>();
            var sut = Create(onPropertyChanged: (_, e) => notifications.Add(e.PropertyName));
            sut.SetValue(UpdatedValue);
            sut.Value.Should().Be(UpdatedValue);
            notifications.Should().Equal(nameof(sut.Value));
        }

        [Fact]
        public void ShouldNotRaisePropertyChangedWhenValueIsUnchanged()
        {
            var notificationCount = 0;
            var sut = Create(onPropertyChanged: (_, _) => notificationCount++);
            sut.SetValue(InitialValue);
            notificationCount.Should().Be(0);
        }
    }

    public class PersistentValue
    {
        [Fact]
        public void ShouldGetAndSetValueRegardlessOfUserEditability()
        {
            var sut = Create();
            IPersistenceOverrideInterfaceData<string> persistenceData = sut;
            persistenceData.PersistentValue.Should().Be(InitialValue);
            persistenceData.PersistentValue = UpdatedValue;
            sut.Value.Should().Be(UpdatedValue);
        }
    }

    public class Definition
    {
        [Fact]
        public void ShouldRaisePropertyChangedWhenUpdated()
        {
            var notifications = new List<string?>();
            var sut = Create(onPropertyChanged: (_, e) => notifications.Add(e.PropertyName));
            sut.Definition = new TestDefinition();
            notifications.Should().Equal(nameof(sut.Definition));
        }
    }

    public class PersistenceBehaviour
    {
        [Fact]
        public void ShouldRaisePropertyChangedWhenUpdated()
        {
            var notifications = new List<string?>();
            var sut = Create(onPropertyChanged: (_, e) => notifications.Add(e.PropertyName));
            sut.PersistenceBehaviour = (InterfacePersistenceBehaviour)int.MaxValue;
            notifications.Should().Equal(nameof(sut.PersistenceBehaviour));
        }
    }

    private static InterfaceData<TestDefinition, string> Create(bool isUserEditable = false, PropertyChangedEventHandler? onPropertyChanged = null)
    {
        var sut = new InterfaceData<TestDefinition, string>
        {
            Name = Name,
            IsUserEditable = isUserEditable,
            Value = InitialValue
        };

        if (onPropertyChanged is not null) 
            sut.PropertyChanged += onPropertyChanged;

        return sut;
    }

    private sealed class TestDefinition : IUserInterfaceDefinition;
}
