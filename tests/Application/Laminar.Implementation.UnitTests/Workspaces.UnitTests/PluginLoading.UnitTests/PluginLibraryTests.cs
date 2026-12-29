using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Laminar.Contracts.Base;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading;
using NSubstitute.ExceptionExtensions;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests;

public static class PluginLibraryTests
{
    public class AddSource
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public async Task ShouldRegisterSourceAndMarkItAsLoading()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            sut.Sources.Should().ContainSingle()
                .Which.Should().BeSameAs(source.Substitute);

            sut.CurrentlyLoadingSources.Should().ContainSingle()
                .Which.Should().BeSameAs(source.Substitute);

            source.Complete();
            await loading;
        }

        [Fact]
        public async Task ShouldRemoveSourceFromCurrentlyLoadingWhenReloadCompletes()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Complete();
            await loading;

            sut.CurrentlyLoadingSources.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldRegisterDiscoveredPlugins()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(CreatePluginId("plugin.one", "1.0.0"));
            source.Publish(CreatePluginId("plugin.two", "1.0.0"));
            source.Complete();
            await loading;

            sut.LoadedPlugins.Select(x => x.Id)
                .Should().BeEquivalentTo("plugin.one", "plugin.two");
        }

        [Fact]
        public async Task ShouldNotRegisterDuplicatePluginIdTwice()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(plugin);
            source.Publish(plugin);
            source.Complete();
            await loading;

            sut.LoadedPlugins.Should().ContainSingle();
        }

        [Fact]
        public async Task ShouldRegisterMultipleVersionsOfPluginFromSameSource()
        {
            var version1 = CreatePluginId(PluginId, "1.0.0");
            var version2 = CreatePluginId(PluginId, "2.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(version1);
            source.Publish(version2);
            source.Complete();

            await loading;

            sut.LoadedPlugins.Should().ContainSingle();

            sut.LoadedPlugins.Single().AllVersions.Should().BeEquivalentTo([version1.Version, version2.Version]);
        }
        
        [Fact]
        public async Task ShouldNotAddSameSourceTwice()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var firstLoading = sut.AddSource(source.Substitute);
            await source.Started;

            await sut.AddSource(source.Substitute);

            sut.Sources.Should().ContainSingle();
            source.Substitute.Received(1).Reload(Arg.Any<CancellationToken>());

            source.Complete();
            await firstLoading;
        }

        [Fact]
        public async Task ShouldRegisterSourceOnlyOnceWhenAddedConcurrently()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var first = sut.AddSource(source.Substitute);
            var second = sut.AddSource(source.Substitute);

            await source.Started;
            await second;

            sut.Sources.Should().ContainSingle();
            source.Substitute.Received(1).Reload(Arg.Any<CancellationToken>());

            source.Complete();
            await first;
        }

        [Fact]
        public async Task ShouldRemoveSourceWhenReloadFails()
        {
            var exception = new InvalidOperationException("Test exception");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Fail(exception);
            await loading;

            sut.Sources.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldRemovePreviouslyDiscoveredPluginsWhenReloadFails()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var exception = new InvalidOperationException("Reload failed");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(plugin);

            // Allow the source to process the published plugin before failing.
            await WaitUntilPluginIsRegistered(sut, PluginId);

            source.Fail(exception);
            await loading;

            sut.Sources.Should().BeEmpty();
            sut.LoadedPlugins.Should().BeEmpty();
            sut.CurrentlyLoadingSources.Should().BeEmpty();
        }
        
        [Fact]
        public async Task ShouldReportReloadExceptionToExceptionHandler()
        {
            var exception = new InvalidOperationException("Test exception");
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            exceptionHandler.OnExceptionAsync(Arg.Any<Exception>())
                .Returns(Task.CompletedTask);

            var source = CreateSource();
            var sut = CreateFactory(exceptionHandler);

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Fail(exception);
            await loading;

            await exceptionHandler.Received(1).OnExceptionAsync(exception);
        }

        [Fact]
        public async Task ShouldRemoveSourceFromCurrentlyLoadingWhenReloadThrows()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Fail(new InvalidOperationException());
            await loading;

            sut.CurrentlyLoadingSources.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldNotReportExpectedCancellationToExceptionHandler()
        {
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            exceptionHandler.OnExceptionAsync(Arg.Any<Exception>())
                .Returns(Task.CompletedTask);

            var source = CreateSource();
            var sut = CreateFactory(exceptionHandler);

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            sut.RemoveSource(source.Substitute);
            await loading;

            await exceptionHandler.DidNotReceive()
                .OnExceptionAsync(Arg.Any<Exception>());
        }

        [Fact]
        public async Task ShouldNotRegisterPluginsDiscoveredBeforeRemovalCompletes()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            sut.RemoveSource(source.Substitute);

            source.Publish(CreatePluginId("plugin.one", "1.0.0"));

            await loading.WaitAsync(TimeSpan.FromSeconds(2));

            sut.LoadedPlugins.Should().BeEmpty();
        }
    }
    
    public class RemoveSource
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public async Task ShouldRemoveSourceAndCancelItsLoading()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            sut.RemoveSource(source.Substitute);

            sut.Sources.Should().BeEmpty();

            await loading;

            sut.CurrentlyLoadingSources.Should().BeEmpty();
        }

        [Fact]
        public void ShouldDoNothingWhenSourceDoesNotExist()
        {
            var sut = CreateFactory();

            var action = () => sut.RemoveSource(Substitute.For<IPluginSource>());

            action.Should().NotThrow();
            sut.Sources.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldRemovePluginsProvidedExclusivelyBySource()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(plugin);
            source.Complete();
            await loading;

            sut.LoadedPlugins.Should().ContainSingle();

            sut.RemoveSource(source.Substitute);

            sut.LoadedPlugins.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldRemoveOnlyVersionsProvidedByRemovedSource()
        {
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            await sourceA.Started;
            sourceA.Publish(CreatePluginId(PluginId, "1.0.0"));
            sourceA.Complete();
            await loadingA;

            var loadingB = sut.AddSource(sourceB.Substitute);
            await sourceB.Started;
            sourceB.Publish(CreatePluginId(PluginId, "2.0.0"));
            sourceB.Complete();
            await loadingB;

            sut.LoadedPlugins.Should().ContainSingle();

            sut.RemoveSource(sourceA.Substitute);

            sut.LoadedPlugins.Should().ContainSingle();
        }

        [Fact]
        public async Task ShouldRemoveAllPluginsProvidedByRemovedSource()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(CreatePluginId("plugin.one", "1.0.0"));
            source.Publish(CreatePluginId("plugin.two", "1.0.0"));
            source.Complete();

            await loading;

            sut.LoadedPlugins.Select(x => x.Id)
                .Should().BeEquivalentTo("plugin.one", "plugin.two");

            sut.RemoveSource(source.Substitute);

            sut.LoadedPlugins.Should().BeEmpty();
        }
        
        [Fact]
        public async Task ShouldKeepPluginWhenAnotherSourceProvidesSameVersion()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            await sourceA.Started;
            sourceA.Publish(plugin);
            sourceA.Complete();
            await loadingA;

            var loadingB = sut.AddSource(sourceB.Substitute);
            await sourceB.Started;
            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            sut.RemoveSource(sourceA.Substitute);

            sut.LoadedPlugins.Should().ContainSingle();
        }

        [Fact]
        public async Task ShouldDoNothingWhenSourceIsRemovedTwice()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            sut.RemoveSource(source.Substitute);
            sut.RemoveSource(source.Substitute);

            sut.Sources.Should().BeEmpty();

            await loading;
        }

        [Fact]
        public async Task ShouldNotCancelOtherSourcesWhenRemovingSource()
        {
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sut.RemoveSource(sourceA.Substitute);

            sourceA.CancellationRequested.IsCompleted.Should().BeTrue();
            sourceB.CancellationRequested.IsCompleted.Should().BeFalse();
            sut.Sources.Should().ContainSingle().Which.Should().BeSameAs(sourceB.Substitute);
            sut.CurrentlyLoadingSources.Should().ContainSingle().Which.Should().BeSameAs(sourceB.Substitute);
            
            await sourceA.CancellationRequested;
            sourceB.Complete();
            await Task.WhenAll(loadingA, loadingB);
        }

        [Fact]
        public async Task ShouldAllowRemovalAfterLoadingHasCompleted()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Complete();
            await loading;

            var action = () => sut.RemoveSource(source.Substitute);

            action.Should().NotThrow();
            sut.Sources.Should().BeEmpty();
        }
    }
    
    public class ChangeSourcePriority
    {
        [Fact]
        public async Task ShouldMoveSourceToHigherPriority()
        {
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sut.ChangeSourcePriority(sourceB.Substitute, 0).Should().BeTrue();

            sut.Sources.Should().Equal(sourceB.Substitute, sourceA.Substitute);

            sourceA.Complete();
            sourceB.Complete();
            await Task.WhenAll(loadingA, loadingB);
        }

        [Fact]
        public async Task ShouldMoveSourceToLowerPriority()
        {
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sut.ChangeSourcePriority(sourceA.Substitute, 1).Should().BeTrue();

            sut.Sources.Should().Equal(sourceB.Substitute, sourceA.Substitute);

            sourceA.Complete();
            sourceB.Complete();
            await Task.WhenAll(loadingA, loadingB);
        }

        [Fact]
        public async Task ShouldReturnTrueWhenPriorityDoesNotChange()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            var result = sut.ChangeSourcePriority(source.Substitute, 0);

            result.Should().BeTrue();
            sut.Sources.Should().ContainSingle().Which.Should().BeSameAs(source.Substitute);

            source.Complete();
            await loading;
        }

        [Fact]
        public void ShouldReturnFalseWhenSourceDoesNotExist()
        {
            var sut = CreateFactory();

            var result = sut.ChangeSourcePriority(
                Substitute.For<IPluginSource>(), 0);

            result.Should().BeFalse();
        }

        [Fact]
        public async Task ShouldReturnFalseWhenPriorityIsNegative()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            var result = sut.ChangeSourcePriority(source.Substitute, -1);

            result.Should().BeFalse();

            source.Complete();
            await loading;
        }

        [Fact]
        public async Task ShouldReturnFalseWhenPriorityIsEqualToSourceCount()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            var result = sut.ChangeSourcePriority(source.Substitute, 1);

            result.Should().BeFalse();

            source.Complete();
            await loading;
        }

        [Fact]
        public async Task ShouldChangePriorityWhileSourcesAreLoading()
        {
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sut.ChangeSourcePriority(sourceB.Substitute, 0).Should().BeTrue();

            sut.Sources.Should().Equal(sourceB.Substitute, sourceA.Substitute);
            sut.CurrentlyLoadingSources.Should().HaveCount(2);

            sourceA.Complete();
            sourceB.Complete();
            await Task.WhenAll(loadingA, loadingB);
        }
    }
    
    public class GetPluginSourceOrNull
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public async Task ShouldReturnNullWhenNoSourcesExist()
        {
            var sut = CreateFactory();

            var result = await sut.GetPluginSourceOrNull(
                CreatePluginId(PluginId, "1.0.0"));

            result.Should().BeNull();
        }

        [Fact]
        public async Task ShouldReturnSourceWhenItContainsPlugin()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(plugin);
            source.Complete();
            await loading;

            var result = await sut.GetPluginSourceOrNull(plugin);

            result.Should().BeSameAs(source.Substitute);
        }

        [Fact]
        public async Task ShouldReturnNullWhenNoSourceContainsPlugin()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Complete();
            await loading;

            var result = await sut.GetPluginSourceOrNull(
                CreatePluginId(PluginId, "1.0.0"));

            result.Should().BeNull();
        }
        
        [Fact]
        public async Task ShouldReturnHighestPrioritySourceWhenMultipleSourcesContainPlugin()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            await sourceA.Started;
            sourceA.Publish(plugin);
            sourceA.Complete();
            await loadingA;

            var loadingB = sut.AddSource(sourceB.Substitute);
            await sourceB.Started;
            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            var result = await sut.GetPluginSourceOrNull(plugin);

            result.Should().BeSameAs(sourceA.Substitute);
        }

        [Fact]
        public async Task ShouldWaitForLoadingSourceBeforeReturningLookupResult()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            lookup.IsCompleted.Should().BeFalse();

            source.Publish(plugin);
            source.Complete();

            await loading;
            var result = await lookup;

            result.Should().BeSameAs(source.Substitute);
        }

        [Fact]
        public async Task ShouldSearchNextSourceWhenPreviousSourceFinishesWithoutPlugin()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            var lookup = sut.GetPluginSourceOrNull(plugin);

            sourceA.Complete();
            sourceB.Publish(plugin);
            sourceB.Complete();

            await Task.WhenAll(loadingA, loadingB);

            var result = await lookup;

            result.Should().BeSameAs(sourceB.Substitute);
        }

        [Fact]
        public async Task ShouldReturnNewHigherPrioritySourceWhenPriorityChangesDuringLookup()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            sut.ChangeSourcePriority(sourceB.Substitute, 0).Should().BeTrue();

            var result = await lookup;

            result.Should().BeSameAs(sourceB.Substitute);

            sourceA.Complete();
            await loadingA;
        }

        [Fact]
        public async Task ShouldNotReturnSourceMovedToLowerPriorityWhenHigherPrioritySourceContainsPlugin()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            sut.ChangeSourcePriority(sourceA.Substitute, 1).Should().BeTrue();

            var result = await lookup;

            result.Should().BeSameAs(sourceB.Substitute);

            sourceA.Complete();
            await loadingA;
        }

        [Fact]
        public async Task ShouldHandleMultiplePriorityChangesDuringLookup()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sourceC = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);
            var loadingC = sut.AddSource(sourceC.Substitute);

            await Task.WhenAll(
                sourceA.Started, sourceB.Started, sourceC.Started);

            sourceC.Publish(plugin);
            sourceC.Complete();
            await loadingC;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            sut.ChangeSourcePriority(sourceC.Substitute, 0).Should().BeTrue();
            sut.ChangeSourcePriority(sourceC.Substitute, 1).Should().BeTrue();
            sut.ChangeSourcePriority(sourceC.Substitute, 0).Should().BeTrue();

            var result = await lookup;

            result.Should().BeSameAs(sourceC.Substitute);

            sourceA.Complete();
            sourceB.Complete();
            await Task.WhenAll(loadingA, loadingB);
        }

        [Fact]
        public async Task ShouldContinueSearchingWhenCurrentSourceIsRemovedDuringLoading()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            var loadingB = sut.AddSource(sourceB.Substitute);

            await Task.WhenAll(sourceA.Started, sourceB.Started);

            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            sut.RemoveSource(sourceA.Substitute);

            var result = await lookup;

            result.Should().BeSameAs(sourceB.Substitute);

            await loadingA;
        }

        [Fact]
        public async Task ShouldReturnNullWhenMatchingSourceHasBeenRemoved()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            source.Publish(plugin);
            source.Complete();
            await loading;

            sut.RemoveSource(source.Substitute);

            var result = await sut.GetPluginSourceOrNull(plugin);

            result.Should().BeNull();
        }

        [Fact]
        public async Task ShouldReturnNullWhenAllSourcesAreRemovedDuringLookup()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            var lookup = sut.GetPluginSourceOrNull(
                CreatePluginId(PluginId, "1.0.0"));

            sut.RemoveSource(source.Substitute);

            var result = await lookup;

            result.Should().BeNull();

            await loading;
        }
        
        [Fact]
        public async Task ShouldThrowWhenCancellationTokenIsAlreadyCancelled()
        {
            var sut = CreateFactory();
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            var ct = cts.Token;
            var action = () => sut.GetPluginSourceOrNull(
                CreatePluginId(PluginId, "1.0.0"), ct);

            await action.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task ShouldCancelWhileWaitingForSourceLoading()
        {
            var source = CreateSource();
            var sut = CreateFactory();

            var loading = sut.AddSource(source.Substitute);
            await source.Started;

            using var cts = new CancellationTokenSource();

            var lookup = sut.GetPluginSourceOrNull(CreatePluginId(PluginId, "1.0.0"), cts.Token);

            cts.Cancel();

            lookup.Should().Throws<OperationCanceledException>();

            source.Complete();
            await loading;
        }
        
        [Fact]
        public async Task ShouldFindNewSourceAddedDuringLookup()
        {
            var plugin = CreatePluginId(PluginId, "1.0.0");
            var sourceA = CreateSource();
            var sourceB = CreateSource();
            var sut = CreateFactory();

            var loadingA = sut.AddSource(sourceA.Substitute);
            await sourceA.Started;

            var lookup = sut.GetPluginSourceOrNull(plugin);

            var loadingB = sut.AddSource(sourceB.Substitute);
            await sourceB.Started;

            sourceA.Complete();
            await loadingA;

            sourceB.Publish(plugin);
            sourceB.Complete();
            await loadingB;

            var result = await lookup;

            result.Should().BeSameAs(sourceB.Substitute);
        }
    }
    
    private static PluginLibrary CreateFactory(IExceptionHandler? exceptionHandler = null)
    {
        exceptionHandler ??= Substitute.For<IExceptionHandler>();
        exceptionHandler.OnExceptionAsync(Arg.Any<Exception>()).Returns(Task.CompletedTask);
        return new PluginLibrary(exceptionHandler);
    }

    private static ControlledPluginSource CreateSource() => new();

    private static VersionedPluginId CreatePluginId(string pluginId, string version) => new(pluginId, new SemanticVersion(version));

    private static async Task WaitUntilPluginIsRegistered(PluginLibrary sut, string pluginId)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (sut.LoadedPlugins.All(x => x.Id != pluginId))
        {
            await Task.Delay(10, cts.Token);
        }
    }
    
    private sealed class ControlledPluginSource
    {
        private readonly Channel<VersionedPluginId> _channel = Channel.CreateUnbounded<VersionedPluginId>();

        private readonly ConcurrentDictionary<VersionedPluginId, byte> _plugins = new();

        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource _cancellationRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IPluginSource Substitute { get; } = NSubstitute.Substitute.For<IPluginSource>();

        public Task Started => _started.Task;

        public Task CancellationRequested => _cancellationRequested.Task;

        public ControlledPluginSource()
        {
            Substitute.Reload(Arg.Any<CancellationToken>())
                .Returns(call => ReadAllAsync(call.Arg<CancellationToken>()));

            Substitute.HasPlugin(Arg.Any<VersionedPluginId>())
                .Returns(call => _plugins.ContainsKey(call.Arg<VersionedPluginId>()));
        }

        public void Publish(VersionedPluginId pluginId)
        {
            if (!_channel.Writer.TryWrite(pluginId))
                throw new InvalidOperationException("Source has already completed.");
        }

        public void Complete()
        {
            _channel.Writer.TryComplete();
        }

        public void Fail(Exception exception)
        {
            _channel.Writer.TryComplete(exception);
        }

        private async IAsyncEnumerable<VersionedPluginId> ReadAllAsync([EnumeratorCancellation] CancellationToken ct)
        {
            await using var registration = ct.Register(() => _cancellationRequested.TrySetResult());

            _started.TrySetResult();

            await foreach (var pluginId in _channel.Reader.ReadAllAsync(ct))
            {
                _plugins.TryAdd(pluginId, 0);
                yield return pluginId;
            }
        }
    }
}