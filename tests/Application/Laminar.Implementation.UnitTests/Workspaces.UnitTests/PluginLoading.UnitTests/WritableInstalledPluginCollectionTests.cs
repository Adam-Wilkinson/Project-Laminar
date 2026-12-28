using Laminar.Contracts.Base;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests;

public static class WritableInstalledPluginCollectionTests
{
    public class GetPluginVersionObservable
    {
        private const string PluginId = "plugin.test";
        
        [Fact]
        public void ShouldReturnNullWhenPluginIsNotInstalled()
        {
            var sut = CreateFactory();

            var result = sut.GetPluginVersionObservable(PluginId);

            result.Value.Should().BeNull();
        }

        [Fact]
        public void ShouldReturnInstalledPluginVersion()
        {
            var version = new SemanticVersion(1, 0, 0);
            var installation = CreateInstallation(PluginId, version);
            var sut = CreateFactory(null, installation);

            var result = sut.GetPluginVersionObservable(PluginId);

            result.Value.Should().Be(version);
        }

        [Fact]
        public void ShouldReturnSameObservableForSamePlugin()
        {
            var sut = CreateFactory();

            var first = sut.GetPluginVersionObservable(PluginId);
            var second = sut.GetPluginVersionObservable(PluginId);

            second.Should().BeSameAs(first);
        }
        
        [Fact]
        public void ShouldUpdateObservableWhenPluginIsAddedAndRemoved()
        {
            var version = new SemanticVersion(1, 0, 0);
            var sut = CreateFactory();
            var observable = sut.GetPluginVersionObservable(PluginId);

            sut.Add(CreateInstallation(PluginId, version));

            observable.Value.Should().Be(version);

            sut.Remove(PluginId, out _);

            observable.Value.Should().BeNull();
        }
    }
    
    public class GetPluginVersion
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public void ShouldReturnNullWhenPluginIsNotInstalled()
        {
            var sut = CreateFactory();

            var result = sut.GetPluginVersion(PluginId);

            result.Should().BeNull();
        }

        [Fact]
        public void ShouldReturnInstalledPluginVersion()
        {
            var version = new SemanticVersion(1, 2, 3);
            var sut = CreateFactory(null, CreateInstallation(PluginId, version));

            var result = sut.GetPluginVersion(PluginId);

            result.Should().Be(version);
        }
    }
    
    public class TryGetInstallation
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public void ShouldReturnTrueWhenPluginIsInstalled()
        {
            var installation = CreateInstallation(PluginId);
            var sut = CreateFactory(null, installation);

            var result = sut.TryGetInstallation(PluginId, out var actual);

            result.Should().BeTrue();
            actual.Should().BeSameAs(installation);
        }

        [Fact]
        public void ShouldReturnFalseWhenPluginIsNotInstalled()
        {
            var sut = CreateFactory();

            var result = sut.TryGetInstallation(PluginId, out var actual);

            result.Should().BeFalse();
            actual.Should().BeNull();
        }
    }
    
    public class Add
    {
        private const string PluginId = "plugin.test";
        
        [Fact]
        public void ShouldAddInstallation()
        {
            var installation = CreateInstallation(PluginId);
            var sut = CreateFactory();

            sut.Add(installation);

            sut.Count.Should().Be(1);
            sut.TryGetInstallation(PluginId, out var actual).Should().BeTrue();
            actual.Should().BeSameAs(installation);
        }

        [Fact]
        public void ShouldUpdatePluginVersionObservable()
        {
            var version = new SemanticVersion(1, 0, 0);
            var sut = CreateFactory();
            var observable = sut.GetPluginVersionObservable(PluginId);

            sut.Add(CreateInstallation(PluginId, version));

            observable.Value.Should().Be(version);
        }

        [Fact]
        public void ShouldPublishChangeWithCorrectEventArguments()
        {
            var workspace = Substitute.For<IWorkspace>();
            var sut = new WritableInstalledPluginCollection(
                workspace,
                Substitute.For<IExceptionHandler>());

            PluginChangedEventArgs? actual = null;
            sut.Changed += (_, args) => actual = args;

            sut.Add(CreateInstallation(PluginId));

            actual.Should().NotBeNull();
            actual!.PluginId.Should().Be(PluginId);
            actual.ChangeType.Should().Be(PluginChangedType.Added);
            actual.ChangedWorkspace.Should().BeSameAs(workspace);
        }

        [Fact]
        public void ShouldThrowWhenPluginAlreadyExists()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));

            var action = () => sut.Add(CreateInstallation(PluginId));

            action.Should().Throw<ArgumentException>();
        }
    }
    
    
    public class Remove
    {
        private const string PluginId = "plugin.test";
        
        [Fact]
        public void ShouldRemoveInstallation()
        {
            var installation = CreateInstallation(PluginId);
            var sut = CreateFactory(null, installation);

            var result = sut.Remove(PluginId, out var actual);

            result.Should().BeTrue();
            actual.Should().BeSameAs(installation);
            sut.Count.Should().Be(0);
            sut.Contains(PluginId).Should().BeFalse();
        }

        [Fact]
        public void ShouldReturnFalseWhenPluginDoesNotExist()
        {
            var sut = CreateFactory();

            var result = sut.Remove(PluginId, out var actual);

            result.Should().BeFalse();
            actual.Should().BeNull();
        }

        [Fact]
        public void ShouldPublishRemovedChange()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));
            var changes = SubscribeToChanges(sut);

            sut.Remove(PluginId, out _);

            changes.Should().ContainSingle()
                .Which.ChangeType.Should().Be(PluginChangedType.Removed);
        }

        [Fact]
        public void ShouldClearPluginVersionObservable()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));
            var observable = sut.GetPluginVersionObservable(PluginId);

            sut.Remove(PluginId, out _);

            observable.Value.Should().BeNull();
        }
    }
    
    public class Collection
    {
        const string PluginId = "plugin.test";
        
        [Fact]
        public void ShouldReturnCorrectCount()
        {
            var sut = CreateFactory(null,
                CreateInstallation("plugin.one"),
                CreateInstallation("plugin.two"));

            sut.Count.Should().Be(2);
        }

        [Fact]
        public void ShouldContainInstalledPlugin()
        {
            var sut = CreateFactory(null,
                CreateInstallation(PluginId));

            sut.Contains(PluginId).Should().BeTrue();
        }

        [Fact]
        public void ShouldNotContainUninstalledPlugin()
        {
            var sut = CreateFactory();

            sut.Contains(PluginId).Should().BeFalse();
        }

        [Fact]
        public void ShouldEnumerateInstalledPluginIds()
        {
            var sut = CreateFactory(null,
                CreateInstallation("plugin.one"),
                CreateInstallation("plugin.two"));

            sut.Should().BeEquivalentTo("plugin.one", "plugin.two");
        }

        [Fact]
        public void ShouldReturnVersionedPlugins()
        {
            var first = CreateVersionedPluginId("plugin.one", "1.0.0");
            var second = CreateVersionedPluginId("plugin.two", "2.0.0");
            var sut = CreateFactory(null,
                CreateInstallation(first),
                CreateInstallation(second));

            var result = sut.GetVersionedPlugins();

            result.Should().BeEquivalentTo([first, second]);
        }
    }
    
    
    public class ItemEvents
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public void ShouldPublishItemAdded()
        {
            var sut = CreateFactory();
            var added = new List<string>();
            sut.ItemAdded += (_, id) => added.Add(id);

            sut.Add(CreateInstallation(PluginId));

            added.Should().ContainSingle().Which.Should().Be(PluginId);
        }

        [Fact]
        public void ShouldPublishItemRemoved()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));
            var removed = new List<string>();
            sut.ItemRemoved += (_, id) => removed.Add(id);

            sut.Remove(PluginId, out _);

            removed.Should().ContainSingle().Which.Should().Be(PluginId);
        }
    }
    
    public class ModificationScope
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public void ShouldPublishChangesImmediatelyWhenScopeIsNotActive()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            sut.Add(CreateInstallation(PluginId));

            changes.Should().ContainSingle()
                .Which.ChangeType.Should().Be(PluginChangedType.Added);
        }

        [Fact]
        public void ShouldDeferChangesUntilScopeIsDisposed()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                sut.Add(CreateInstallation(PluginId));

                changes.Should().BeEmpty();
            }

            changes.Should().ContainSingle()
                .Which.ChangeType.Should().Be(PluginChangedType.Added);
        }

        [Fact]
        public void ShouldNotPublishChangesWhenNestedScopeIsDisposed()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                using (sut.CreateModificationScope())
                {
                    sut.Add(CreateInstallation(PluginId));
                }

                changes.Should().BeEmpty();
            }

            changes.Should().ContainSingle();
        }

        [Fact]
        public void ShouldPublishChangesWhenOutermostScopeIsDisposed()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            var outer = sut.CreateModificationScope();
            var inner = sut.CreateModificationScope();

            sut.Add(CreateInstallation(PluginId));

            outer.Dispose();
            changes.Should().BeEmpty();

            inner.Dispose();
            changes.Should().ContainSingle();
        }

        [Fact]
        public void ShouldNotPublishChangesWhenScopeIsDisposedTwice()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);
            var scope = sut.CreateModificationScope();

            sut.Add(CreateInstallation(PluginId));

            scope.Dispose();
            scope.Dispose();

            changes.Should().ContainSingle();
        }

        [Fact]
        public void ShouldCancelChangeWhenPluginIsAddedAndRemoved()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                sut.Add(CreateInstallation(PluginId));
                sut.Remove(PluginId, out _);
            }

            changes.Should().BeEmpty();
        }

        [Fact]
        public void ShouldPublishChangedWhenPluginIsRemovedAndAdded()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                sut.Remove(PluginId, out _);
                sut.Add(CreateInstallation(PluginId));
            }

            changes.Should().ContainSingle().Which.ChangeType.Should().Be(PluginChangedType.Changed);
        }

        [Fact]
        public void ShouldPublishRemovedWhenPluginIsRemovedReinstalledAndRemovedAgain()
        {
            var sut = CreateFactory(null, CreateInstallation(PluginId));
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                sut.Remove(PluginId, out _);
                sut.Add(CreateInstallation(PluginId));
                sut.Remove(PluginId, out _);
            }

            changes.Should().ContainSingle().Which.ChangeType.Should().Be(PluginChangedType.Removed);
        }

        [Fact]
        public void ShouldPublishChangesForDifferentPlugins()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
                sut.Add(CreateInstallation("plugin.one"));
                sut.Add(CreateInstallation("plugin.two"));
            }

            changes.Should().HaveCount(2);
            changes.Select(x => x.PluginId).Should().BeEquivalentTo("plugin.one", "plugin.two");
        }
        
        [Fact]
        public void ShouldNotPublishChangesWhenScopeIsDisposedWithoutModifications()
        {
            var sut = CreateFactory();
            var changes = SubscribeToChanges(sut);

            using (sut.CreateModificationScope())
            {
            }

            changes.Should().BeEmpty();
        }
    }
    
    public class ChangedEventExceptionHandling
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public void ShouldReportSubscriberExceptionsToExceptionHandler()
        {
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(exceptionHandler: exceptionHandler);
            var exception = new InvalidOperationException("Test exception");

            sut.Changed += (_, _) => throw exception;

            sut.Add(CreateInstallation(PluginId));

            exceptionHandler.Received(1).OnException(exception);
        }

        [Fact]
        public void ShouldContinueInvokingHandlersWhenHandlerThrows()
        {
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(exceptionHandler: exceptionHandler);
            var invoked = false;

            sut.Changed += (_, _) => throw new InvalidOperationException();
            sut.Changed += (_, _) => invoked = true;

            sut.Add(CreateInstallation(PluginId));

            invoked.Should().BeTrue();
        }

        [Fact]
        public void ShouldContinuePublishingChangesWhenHandlerThrows()
        {
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(exceptionHandler: exceptionHandler);
            var changes = new List<PluginChangedEventArgs>();

            sut.Changed += (_, _) => throw new InvalidOperationException();
            sut.Changed += (_, args) => changes.Add(args);

            using (sut.CreateModificationScope())
            {
                sut.Add(CreateInstallation("plugin.one"));
                sut.Add(CreateInstallation("plugin.two"));
            }

            changes.Select(x => x.PluginId)
                .Should()
                .BeEquivalentTo("plugin.one", "plugin.two");
        }
    }


    
    private static WritableInstalledPluginCollection CreateFactory(
        IExceptionHandler? exceptionHandler = null,
        params IPluginInstallation[] installations)
    {
        var sut = new WritableInstalledPluginCollection(
            Substitute.For<IWorkspace>(),
            exceptionHandler ?? Substitute.For<IExceptionHandler>());

        foreach (var installation in installations)
        {
            sut.Add(installation);
        }

        return sut;
    }

    private static IPluginInstallation CreateInstallation(string pluginId, SemanticVersion? version = null) 
        => CreateInstallation(CreateVersionedPluginId(pluginId, version?.ToString() ?? "1.0.0"));

    private static IPluginInstallation CreateInstallation(VersionedPluginId pluginId)
    {
        var installation = Substitute.For<IPluginInstallation>();
        installation.PluginId.Returns(pluginId);
        return installation;
    }

    private static VersionedPluginId CreateVersionedPluginId(string pluginId, string version) =>
        new(pluginId, new SemanticVersion(version));

    private static List<PluginChangedEventArgs> SubscribeToChanges(
        WritableInstalledPluginCollection sut)
    {
        var changes = new List<PluginChangedEventArgs>();
        sut.Changed += (_, args) => changes.Add(args);
        return changes;
    }
}