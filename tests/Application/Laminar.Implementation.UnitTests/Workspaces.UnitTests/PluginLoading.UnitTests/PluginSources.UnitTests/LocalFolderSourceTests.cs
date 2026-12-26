using System.IO.Compression;
using System.Text.Json;
using Laminar.Contracts.Base;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.DataManagement;
using Laminar.Domain.Exceptions;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading.PluginSources;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests.PluginSources.UnitTests;

public static class LocalFolderSourceTests
{
    public class Constructor
    {
        [Fact]
        public void ShouldExposeName()
        {
            var sut = CreateFactory(name: "Local Plugins");

            sut.Name.Should().Be("Local Plugins");
        }

        [Fact]
        public void ShouldExposeEmptyPluginsInitially()
        {
            var sut = CreateFactory();

            sut.Plugins.Should().BeEmpty();
        }
    }
    
    public class Reload
    {
        [Fact]
        public async Task ShouldEnumeratePluginPackagesFromDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
            fileSystem.Received(1).EnumerateChildren(PluginLocation, "*.plpkg");
        }

        [Fact]
        public async Task ShouldReturnMultiplePlugins()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "2.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().BeEquivalentTo([firstPlugin, secondPlugin]);
        }

        [Fact]
        public async Task ShouldReturnMultipleVersionsOfSamePlugin()
        {
            var firstPlugin = CreatePluginId("plugin.test", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.test", "2.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().BeEquivalentTo([firstPlugin, secondPlugin]);
        }

        [Fact]
        public async Task ShouldIgnoreFilesWithoutMatchingPackageExtension()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var pluginManifest = CreateManifestJson(pluginId);
            var pluginPath = CreatePackagePath(pluginId);
            var pluginPackage = CreatePackage(pluginPath, pluginManifest);
            var fileSystem = CreateFileSystemWithPackages(PluginLocation.ChildPath("readme.txt"), pluginPackage);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldReportPackagesWithoutManifest()
        {
            var package = CreatePackagePath("plugin.test.plpkg");
            var fileSystem = CreateFileSystemWithPackages(package);
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();

            await handler.Received(1).OnExceptionAsync(
                Arg.Is<InvalidPluginFormatException>(ex => ex.Message.Contains(package.NameAndExtension)),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldContinueLoadingPluginsWhenPackageHasNoManifest()
        {
            var validPlugin = CreatePluginId("plugin.valid", "1.0.0");
            var validPluginPath = CreatePackagePath(validPlugin);
            var invalidPackage = CreatePackagePath("invalid.plpkg");
            var validPluginManifest = CreateManifestJson(validPlugin);
            var validPackage = CreatePackage(validPluginPath, validPluginManifest);
            
            var fileSystem = CreateFileSystemWithPackages(invalidPackage, validPackage);

            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(validPlugin);
            await handler.Received(1).OnExceptionAsync(Arg.Any<InvalidPluginFormatException>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldReportInvalidJsonManifest()
        {
            var package = CreatePackagePath("invalid-json.plpkg");
            var fileSystem = CreateFileSystemWithPackages(
                CreatePackage(package, "{ invalid json"));

            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1).OnExceptionAsync(
                Arg.Any<JsonException>(),
                Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData("not-a-version")]
        [InlineData("")]
        public async Task ShouldReportInvalidPluginVersion(string version)
        {
            var package = CreatePackagePath("invalid-version.plpkg");
            var fileSystem = CreateFileSystemWithPackages(
                CreatePackage(package, CreateManifestJson("plugin.test", version)));

            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1).OnExceptionAsync(
                Arg.Is<FormatException>(ex => true),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldReportInvalidPluginId()
        {
            var package = CreatePackagePath("invalid-id.plpkg");
            var fileSystem = CreateFileSystemWithPackages(
                CreatePackage(package, CreateManifestJson("", "1.0.0")));

            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1).OnExceptionAsync(
                Arg.Any<Exception>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldSkipDuplicatePlugins()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");

            var fileSystem = CreateFileSystemWithPackages(
                CreatePackage(CreatePackagePath("first.plpkg"), CreateManifestJson(pluginId)),
                CreatePackage(CreatePackagePath("second.plpkg"), CreateManifestJson(pluginId)));

            var logger = Substitute.For<ILogger<LocalFolderSource>>();
            var sut = CreateFactory(fileSystem: fileSystem, logger: logger);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldClearPreviouslyLoadedPluginsWhenReloadStarts()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);

            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg")
                .Returns([CreatePackagePath(secondPlugin)]);

            ConfigurePackage(fileSystem, CreatePackagePath(secondPlugin), CreateManifestJson(secondPlugin));

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(secondPlugin);
        }

        [Fact]
        public async Task ShouldExposeDiscoveredPluginsImmediately()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await using var enumerator = sut.Reload().GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();
            sut.Plugins.Should().Contain(firstPlugin);
            sut.Plugins.Should().NotContain(secondPlugin);

            (await enumerator.MoveNextAsync()).Should().BeTrue();
            sut.Plugins.Should().Contain(firstPlugin);
            sut.Plugins.Should().Contain(secondPlugin);
        }

        [Fact]
        public async Task ShouldRetainDiscoveredPluginsWhenReloadIsCancelled()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            using var cancellationTokenSource = new CancellationTokenSource();

            await using var enumerator = sut.Reload(cancellationTokenSource.Token).GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();
            enumerator.Current.Should().Be(firstPlugin);

            cancellationTokenSource.Cancel();

            var act = async () => await enumerator.MoveNextAsync();

            await act.Should().ThrowAsync<OperationCanceledException>();

            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);
        }

        [Fact]
        public async Task ShouldThrowWhenCancellationIsRequestedBeforeReload()
        {
            var sut = CreateFactory();

            using var cancellationTokenSource = new CancellationTokenSource();
            await cancellationTokenSource.CancelAsync();

            var act = () => ReloadAll(sut, cancellationTokenSource.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task ShouldPassCancellationTokenToExceptionHandler()
        {
            var package = CreatePackagePath("invalid.plpkg");
            var fileSystem = CreateFileSystemWithPackages(package);
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            using var cancellationTokenSource = new CancellationTokenSource();

            await ReloadAll(sut, cancellationTokenSource.Token);

            await handler.Received(1).OnExceptionAsync(
                Arg.Any<InvalidPluginFormatException>(),
                cancellationTokenSource.Token);
        }
    }
    
    public class Plugins
    {
        [Fact]
        public async Task ShouldExposeDiscoveredPlugins()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(pluginId));

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldExposeMultipleDiscoveredPlugins()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "2.0.0");

            var sut = CreateFactory(
                fileSystem: CreateFileSystemWithPlugins(firstPlugin, secondPlugin));

            await ReloadAll(sut);

            sut.Plugins.Should().BeEquivalentTo([firstPlugin, secondPlugin]);
        }

        [Fact]
        public async Task ShouldExposeLiveCollection()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var plugins = sut.Plugins;

            await ReloadAll(sut);

            plugins.Should().Contain(firstPlugin);
            plugins.Should().Contain(secondPlugin);
        }

        [Fact]
        public async Task ShouldReflectPluginsRemovedByReload()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            var plugins = sut.Plugins;
            plugins.Should().Contain(pluginId);

            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([]);

            await ReloadAll(sut);

            plugins.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldExposePluginsDiscoveredDuringEnumeration()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await using var enumerator = sut.Reload().GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();

            sut.Plugins.Should().Contain(firstPlugin);
            sut.Plugins.Should().NotContain(secondPlugin);

            (await enumerator.MoveNextAsync()).Should().BeTrue();

            sut.Plugins.Should().Contain(firstPlugin);
            sut.Plugins.Should().Contain(secondPlugin);
        }

        [Fact]
        public async Task ShouldRetainDiscoveredPluginsWhenEnumerationIsStoppedEarly()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await using (var enumerator = sut.Reload().GetAsyncEnumerator())
            {
                (await enumerator.MoveNextAsync()).Should().BeTrue();
                enumerator.Current.Should().Be(firstPlugin);
            }

            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);
        }
    }
    
    public class HasPlugin
    {
        [Fact]
        public async Task ShouldReturnTrueWhenPluginExists()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(pluginId));

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeTrue();
        }

        [Fact]
        public void ShouldReturnFalseWhenPluginDoesNotExist()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory();

            sut.HasPlugin(pluginId).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldReturnTrueForCorrectPluginVersion()
        {
            var firstPlugin = CreatePluginId("plugin.test", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.test", "2.0.0");

            var sut = CreateFactory(
                fileSystem: CreateFileSystemWithPlugins(firstPlugin, secondPlugin));

            await ReloadAll(sut);

            sut.HasPlugin(firstPlugin).Should().BeTrue();
            sut.HasPlugin(secondPlugin).Should().BeTrue();
        }

        [Fact]
        public async Task ShouldReturnFalseForDifferentPluginVersion()
        {
            var loadedPlugin = CreatePluginId("plugin.test", "1.0.0");
            var unloadedPlugin = CreatePluginId("plugin.test", "2.0.0");

            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(loadedPlugin));

            await ReloadAll(sut);

            sut.HasPlugin(unloadedPlugin).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldReturnFalseForDifferentPluginName()
        {
            var loadedPlugin = CreatePluginId("plugin.first", "1.0.0");
            var unloadedPlugin = CreatePluginId("plugin.second", "1.0.0");

            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(loadedPlugin));

            await ReloadAll(sut);

            sut.HasPlugin(unloadedPlugin).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldReturnFalseAfterPluginIsRemovedByReload()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeTrue();

            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([]);

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldReturnTrueForPluginDiscoveredDuringEnumeration()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(pluginId));

            await using var enumerator = sut.Reload().GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();

            sut.HasPlugin(pluginId).Should().BeTrue();
        }

        [Fact]
        public async Task ShouldReturnTrueForPreviouslyDiscoveredPluginWhenReloadIsCancelled()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var sut = CreateFactory(
                fileSystem: CreateFileSystemWithPlugins(firstPlugin, secondPlugin));

            using var cancellationTokenSource = new CancellationTokenSource();

            await using var enumerator = sut.Reload(cancellationTokenSource.Token).GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();

            cancellationTokenSource.Cancel();

            var act = async () => await enumerator.MoveNextAsync();
            await act.Should().ThrowAsync<OperationCanceledException>();

            sut.HasPlugin(firstPlugin).Should().BeTrue();
            sut.HasPlugin(secondPlugin).Should().BeFalse();
        }
    }
    
    public class InstallPlugin
    {
        [Fact]
        public async Task ShouldReturnPluginNotFoundWhenPluginDoesNotExist()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var installer = Substitute.For<IPluginInstaller>();
            var sut = CreateFactory(pluginInstaller: installer);

            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<PluginNotFoundException>();
            await installer.DidNotReceiveWithAnyArgs()
                .InstallFromFolder(default, default, default!, default);
        }

        [Fact]
        public async Task ShouldOpenCorrectPluginPackage()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var packagePath = CreatePackagePath(pluginId);

            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            await sut.InstallPlugin(pluginId, context);

            fileSystem.Received(2).OpenRead(packagePath);
        }

        [Fact]
        public async Task ShouldExtractPluginArchiveToOfflineCache()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            await sut.InstallPlugin(pluginId, context);

            await sharedContext.Received(1).ExtractPluginStreamToOfflineCache(
                Arg.Any<Stream>(),
                pluginId,
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldPassCancellationTokenToOfflineCacheExtraction()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            using var cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cancellationTokenSource.Token;

            await sut.InstallPlugin(pluginId, context, cancellationToken);

            await sharedContext.Received(1).ExtractPluginStreamToOfflineCache(
                Arg.Any<Stream>(),
                pluginId,
                cancellationToken);
        }

        [Fact]
        public async Task ShouldReturnFailureWhenOfflineCacheExtractionFails()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            sharedContext
                .ExtractPluginStreamToOfflineCache(
                    Arg.Any<Stream>(),
                    pluginId,
                    Arg.Any<CancellationToken>())
                .Returns((FileSystemPath?)null);

            var installer = Substitute.For<IPluginInstaller>();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext,
                pluginInstaller: installer);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.HasError.Should().BeTrue();
            result.Exception.Should()
                .BeOfType<InvalidOperationException>()
                .Which.Message.Should().Contain($"Unable to stream plugin {pluginId} to offline cache");

            await installer.DidNotReceiveWithAnyArgs()
                .InstallFromFolder(default, default, default!, default);
        }

        [Fact]
        public async Task ShouldDelegateInstallationToPluginInstaller()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");

            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            sharedContext
                .ExtractPluginStreamToOfflineCache(
                    Arg.Any<Stream>(),
                    pluginId,
                    Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var installer = Substitute.For<IPluginInstaller>();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext,
                pluginInstaller: installer);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            await sut.InstallPlugin(pluginId, context);

            await installer.Received(1).InstallFromFolder(
                pluginPath,
                pluginId,
                context,
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldPassCancellationTokenToPluginInstaller()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");

            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            sharedContext
                .ExtractPluginStreamToOfflineCache(
                    Arg.Any<Stream>(),
                    pluginId,
                    Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var installer = Substitute.For<IPluginInstaller>();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext,
                pluginInstaller: installer);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            using var cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cancellationTokenSource.Token;

            await sut.InstallPlugin(pluginId, context, cancellationToken);

            await installer.Received(1).InstallFromFolder(
                pluginPath,
                pluginId,
                context,
                cancellationToken);
        }

        [Fact]
        public async Task ShouldReturnInstallationResult()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");

            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            sharedContext
                .ExtractPluginStreamToOfflineCache(
                    Arg.Any<Stream>(),
                    pluginId,
                    Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var installation = Substitute.For<IPluginInstallation>();
            var expected = new MayError<IPluginInstallation>(installation);

            var installer = Substitute.For<IPluginInstaller>();

            installer
                .InstallFromFolder(
                    pluginPath,
                    pluginId,
                    Arg.Any<IPluginModificationContext>(),
                    Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext,
                pluginInstaller: installer);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldReturnInstallationFailure()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");

            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();

            sharedContext
                .ExtractPluginStreamToOfflineCache(
                    Arg.Any<Stream>(),
                    pluginId,
                    Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var exception = new InvalidOperationException("Installation failed");
            var expected = new MayError<IPluginInstallation>(exception);

            var installer = Substitute.For<IPluginInstaller>();

            installer
                .InstallFromFolder(
                    Arg.Any<FileSystemPath>(),
                    pluginId,
                    Arg.Any<IPluginModificationContext>(),
                    Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: sharedContext,
                pluginInstaller: installer);

            await ReloadAll(sut);

            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldNotExtractPluginWhenPluginDoesNotExist()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sharedContext = Substitute.For<ISharedPluginContext>();

            var sut = CreateFactory(sharedContext: sharedContext);

            var context = Substitute.For<IPluginModificationContext>();

            await sut.InstallPlugin(pluginId, context);

            await sharedContext.DidNotReceiveWithAnyArgs()
                .ExtractPluginStreamToOfflineCache(default!, default, default);
        }
    }
    
    public class GetManifest
    {
        [Fact]
        public async Task ShouldReturnManifestForDiscoveredPlugin()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            var result = await sut.GetManifest(pluginId);

            ((string)result.Id).Should().Be(pluginId.Name);
            ((string)result.Version).Should().Be(pluginId.Version.ToString());
        }

        [Fact]
        public async Task ShouldReturnManifestFromCorrectPluginPackage()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "2.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            var firstManifest = await sut.GetManifest(firstPlugin);
            var secondManifest = await sut.GetManifest(secondPlugin);

            ((string)firstManifest.Id).Should().Be(firstPlugin.Name);
            ((string)firstManifest.Version).Should().Be(firstPlugin.Version.ToString());

            ((string)secondManifest.Id).Should().Be(secondPlugin.Name);
            ((string)secondManifest.Version).Should().Be(secondPlugin.Version.ToString());
        }

        [Fact]
        public async Task ShouldReturnCorrectManifestForDifferentPluginVersions()
        {
            var firstPlugin = CreatePluginId("plugin.test", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.test", "2.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            var firstManifest = await sut.GetManifest(firstPlugin);
            var secondManifest = await sut.GetManifest(secondPlugin);

            ((string)firstManifest.Version).Should().Be("1.0.0");
            ((string)secondManifest.Version).Should().Be("2.0.0");
        }

        [Fact]
        public async Task ShouldThrowPluginNotFoundWhenPluginDoesNotExist()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory();

            var act = () => sut.GetManifest(pluginId);

            await act.Should()
                .ThrowAsync<PluginNotFoundException>();
        }

        [Fact]
        public async Task ShouldThrowPluginNotFoundWhenPluginHasNotBeenDiscovered()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            var act = () => sut.GetManifest(pluginId);

            await act.Should()
                .ThrowAsync<PluginNotFoundException>();
        }

        [Fact]
        public async Task ShouldThrowPluginNotFoundAfterPluginIsRemovedByReload()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([]);

            await ReloadAll(sut);

            var act = () => sut.GetManifest(pluginId);

            await act.Should()
                .ThrowAsync<PluginNotFoundException>();
        }

        [Fact]
        public async Task ShouldReturnPreviouslyDiscoveredManifestWhenReloadIsCancelled()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            using var cancellationTokenSource = new CancellationTokenSource();

            await using var enumerator = sut.Reload(cancellationTokenSource.Token).GetAsyncEnumerator();

            (await enumerator.MoveNextAsync()).Should().BeTrue();

            cancellationTokenSource.Cancel();

            var act = async () => await enumerator.MoveNextAsync();
            await act.Should().ThrowAsync<OperationCanceledException>();

            var result = await sut.GetManifest(firstPlugin);

            ((string)result.Id).Should().Be(firstPlugin.Name);
        }
    }
    
    private const string TestSourceName = "Local Plugins";

    private static readonly FileSystemPath PluginLocation =
        DataLocations.LocalDataFolder.ChildPath("LocalPlugins");

    private static VersionedPluginId CreatePluginId(string name, string version)
        => new(name, new SemanticVersion(version));

    private static FileSystemPath CreatePackagePath(string filename)
        => PluginLocation.ChildPath(filename);

    private static FileSystemPath CreatePackagePath(VersionedPluginId plugin)
        => CreatePackagePath($"{plugin.Name}-{plugin.Version}.plpkg");

    private static string CreateManifestJson(VersionedPluginId plugin)
        => CreateManifestJson(plugin.Name, plugin.Version.ToString());

    private static string CreateManifestJson(string name, string version)
        => JsonSerializer.Serialize(new
        {
            id = name,
            version
        });
    
    private sealed record TestPackage(FileSystemPath Path, byte[] Contents);

    private static TestPackage CreatePackage(FileSystemPath path, string manifestJson)
    {
        using var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("manifest.json");

            using var entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream);

            writer.Write(manifestJson);
        }

        return new TestPackage(path, stream.ToArray());
    }

    private static byte[] CreateEmptyArchive()
    {
        using var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
        }

        return stream.ToArray();
    }
    
    private static IFileSystem CreateFileSystem()
    {
        var fileSystem = Substitute.For<IFileSystem>();

        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns([]);

        return fileSystem;
    }

    private static IFileSystem CreateFileSystemWithPlugins(
        params VersionedPluginId[] plugins)
    {
        var packages = plugins
            .Select(plugin => CreatePackage(
                CreatePackagePath(plugin),
                CreateManifestJson(plugin)))
            .ToArray();

        return CreateFileSystemWithPackages(packages);
    }

    // Overload for the rootFiles argument used by the Reload tests.
    private static IFileSystem CreateFileSystemWithPlugins(
        VersionedPluginId plugin,
        string[]? rootFiles)
    {
        var fileSystem = CreateFileSystemWithPlugins(plugin);

        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns(
            [
                CreatePackagePath(plugin),
                .. (rootFiles ?? []).Select(CreatePackagePath)
            ]);

        return fileSystem;
    }

    private static IFileSystem CreateFileSystemWithPackages(
        params TestPackage[] packages)
    {
        var fileSystem = CreateFileSystem();

        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns(packages.Select(package => package.Path).ToArray());

        foreach (var package in packages)
        {
            ConfigurePackage(fileSystem, package);
        }

        return fileSystem;
    }

    // Supports packages without manifests.
    private static IFileSystem CreateFileSystemWithPackages(
        params FileSystemPath[] packages)
    {
        var fileSystem = CreateFileSystem();

        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns(packages);

        foreach (var package in packages)
        {
            ConfigurePackage(fileSystem, package, CreateEmptyArchive());
        }

        return fileSystem;
    }

    // Supports the mixed valid/invalid package scenario from Reload tests.
    private static IFileSystem CreateFileSystemWithPackages(
        FileSystemPath packageWithoutManifest,
        TestPackage packageWithManifest)
    {
        return CreateFileSystemWithPackages(
            [
                packageWithoutManifest,
                packageWithManifest.Path
            ],
            [
                packageWithManifest
            ]);
    }
    
    private static IFileSystem CreateFileSystemWithPackages(FileSystemPath[] packagePaths, TestPackage[] packagesWithContents)
    {
        var fileSystem = CreateFileSystem();

        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns(packagePaths);

        var configuredPackages = packagesWithContents
            .ToDictionary(x => x.Path, x => x.Contents);

        foreach (var packagePath in packagePaths)
        {
            ConfigurePackage(
                fileSystem,
                packagePath,
                configuredPackages.TryGetValue(packagePath, out var contents)
                    ? contents
                    : CreateEmptyArchive());
        }

        return fileSystem;
    }
    
    private static void ConfigurePackage(
        IFileSystem fileSystem,
        TestPackage package)
    {
        ConfigurePackage(fileSystem, package.Path, package.Contents);
    }

    private static void ConfigurePackage(
        IFileSystem fileSystem,
        FileSystemPath packagePath,
        string manifestJson)
    {
        var package = CreatePackage(packagePath, manifestJson);

        ConfigurePackage(fileSystem, package);
    }

    private static void ConfigurePackage(
        IFileSystem fileSystem,
        FileSystemPath packagePath,
        byte[] contents)
    {
        fileSystem
            .OpenRead(packagePath)
            .Returns(_ => new MemoryStream(contents, writable: false));
    }
    
    private static async Task<List<VersionedPluginId>> ReloadAll(
        LocalFolderSource sut,
        CancellationToken cancellationToken = default)
    {
        var result = new List<VersionedPluginId>();

        await foreach (var plugin in sut.Reload(cancellationToken))
        {
            result.Add(plugin);
        }

        return result;
    }
    
    private static LocalFolderSource CreateFactory(
        string name = TestSourceName,
        FileSystemPath? path = null,
        IFileSystem? fileSystem = null,
        IExceptionHandler? handler = null,
        IPluginInstaller? pluginInstaller = null,
        ISharedPluginContext? sharedContext = null,
        ILogger<LocalFolderSource>? logger = null)
    {
        fileSystem ??= CreateFileSystem();
        handler ??= Substitute.For<IExceptionHandler>();
        pluginInstaller ??= Substitute.For<IPluginInstaller>();
        sharedContext ??= Substitute.For<ISharedPluginContext>();
        logger ??= Substitute.For<ILogger<LocalFolderSource>>();

        return new LocalFolderSource(
            name,
            path ?? PluginLocation,
            fileSystem,
            handler,
            pluginInstaller,
            sharedContext,
            logger);
    }
}