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
            const string name = "Local Plugins";
            
            var sut = CreateFactory(name: name);
            
            sut.Name.Should().Be(name);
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
        public async Task ShouldDiscoverPackagesFromConfiguredPluginDirectory()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
            fileSystem.Received(1).EnumerateChildren(PluginLocation, "*.plpkg");
        }

        [Fact]
        public async Task ShouldDiscoverAllValidPluginsInDirectory()
        {
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.second", "2.0.0");
            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().Equal(firstPlugin, secondPlugin);
        }

        [Fact]
        public async Task ShouldIgnoreFilesWithoutMatchingPackageExtension()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPackages(
                CreatePackageWithoutManifest("readme.txt"),
                CreatePackage(CreatePackagePath(pluginId), PluginSourceTestHelpers.CreateManifestJson(pluginId)));
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }
        [Fact]
        public async Task ShouldReportPackagesWithoutManifest()
        {
            const string pluginName = "plugin.test.plpkg";
            var fileSystem = CreateFileSystemWithPackages(CreatePackageWithoutManifest(pluginName));
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);
            var result = await ReloadAll(sut);

            result.Should().BeEmpty();

            await handler.Received(1)
                .OnExceptionAsync(
                    Arg.Is<InvalidPluginFormatException>(ex => ex.Message.Contains(pluginName)),
                    Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldContinueLoadingPluginsWhenPackageHasNoManifest()
        {
            var validPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.valid", "1.0.0");
            var validPluginPath = CreatePackagePath(validPlugin);
            var validPluginManifest = PluginSourceTestHelpers.CreateManifestJson(validPlugin);
            var fileSystem = CreateFileSystemWithPackages(
                CreatePackageWithoutManifest("invalid-package.plpkg"),
                CreatePackage(validPluginPath, validPluginManifest));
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
            var fileSystem = CreateFileSystemWithPackages(CreatePackage(package, "{ invalid json"));
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1)
                .OnExceptionAsync(Arg.Any<JsonException>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData("not-a-version")]
        [InlineData("")]
        public async Task ShouldReportInvalidPluginVersion(string version)
        {
            var package = CreatePackagePath("invalid-version.plpkg");
            var fileSystem = CreateFileSystemWithPackages(CreatePackage(package, PluginSourceTestHelpers.CreateManifestJson("plugin.test", version)));
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1)
                .OnExceptionAsync(Arg.Any<FormatException>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldReportInvalidPluginId()
        {
            const string invalidPluginName = "";
            var package = CreatePackagePath("invalid-id.plpkg");
            var fileSystem = CreateFileSystemWithPackages(CreatePackage(package, PluginSourceTestHelpers.CreateManifestJson(invalidPluginName, "1.0.0")));
            var handler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(fileSystem: fileSystem, handler: handler);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
            await handler.Received(1).OnExceptionAsync(
                Arg.Is<InvalidPluginIdException>(ex => ex.InvalidPluginId == invalidPluginName), 
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldSkipDuplicatePlugins()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");

            var fileSystem = CreateFileSystemWithPackages(
                CreatePackage(CreatePackagePath("first.plpkg"), PluginSourceTestHelpers.CreateManifestJson(pluginId)),
                CreatePackage(CreatePackagePath("second.plpkg"), PluginSourceTestHelpers.CreateManifestJson(pluginId)));

            var logger = Substitute.For<ILogger<LocalFolderSource>>();
            var sut = CreateFactory(fileSystem: fileSystem, logger: logger);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldReplacePreviouslyDiscoveredPluginsOnReload()
        {
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.second", "1.0.0");
            var secondPackage = CreatePackage(CreatePackagePath(secondPlugin), PluginSourceTestHelpers.CreateManifestJson(secondPlugin));
            var fileSystem = CreateFileSystemWithPlugins(firstPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);

            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([secondPackage.Path]);
            fileSystem.OpenRead(CreatePackagePath(secondPlugin)).Returns(_ => new MemoryStream(
                secondPackage.Contents,
                writable: false));

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(secondPlugin);
        }

        [Fact]
        public async Task ShouldRetainDiscoveredPluginsWhenReloadIsCancelled()
        {
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.second", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            using var cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cancellationTokenSource.Token;

            await using var enumerator = sut.Reload(cancellationToken).GetAsyncEnumerator(cancellationToken);
            (await enumerator.MoveNextAsync()).Should().BeTrue();
            enumerator.Current.Should().Be(firstPlugin);
            
            await cancellationTokenSource.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);
        }
        [Fact]
        public async Task ShouldThrowWhenCancellationIsRequestedBeforeReload()
        {
            var sut = CreateFactory();
            using var cancellationTokenSource = new CancellationTokenSource();
            await cancellationTokenSource.CancelAsync();

            var cancellationToken = cancellationTokenSource.Token;
            var act = () => ReloadAll(sut, cancellationToken);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
    }
    
    public class Plugins
    {
        [Fact]
        public async Task ShouldIncludeDiscoveredPluginsInPluginsCollection()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(pluginId));

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldReflectPluginsRemovedByReload()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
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
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.second", "1.0.0");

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
    }
    
    public class HasPlugin
    {
        [Fact]
        public void ShouldReturnFalseWhenPluginDoesNotExist()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory();

            sut.HasPlugin(pluginId).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldDistinguishPluginsByVersion()
        {
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.test", "2.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(firstPlugin, secondPlugin));

            await ReloadAll(sut);

            sut.HasPlugin(firstPlugin).Should().BeTrue();
            sut.HasPlugin(secondPlugin).Should().BeTrue();
        }
    }
    
    public class InstallPlugin
    {
        [Fact]
        public async Task ShouldReturnPluginNotFoundAndDoNothingWhenPluginDoesNotExist()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var installer = Substitute.For<IPluginInstaller>();
            var sharedContext = Substitute.For<ISharedPluginContext>();
            var sut = CreateFactory(pluginInstaller: installer, sharedContext: sharedContext);
            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<PluginNotFoundException>();
            await sharedContext.DidNotReceiveWithAnyArgs().ExtractPluginStreamToOfflineCache(null!, default);
            await installer.DidNotReceiveWithAnyArgs().InstallFromFolder(default, default, null!);
        }

        [Fact]
        public async Task ShouldExtractPluginToOfflineCache()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            var sut = CreateFactory(fileSystem: fileSystem, sharedContext: sharedContext);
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
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            sharedContext
                .ExtractPluginStreamToOfflineCache(Arg.Any<Stream>(), pluginId, Arg.Any<CancellationToken>())
                .Returns((FileSystemPath?)null);
            var installer = Substitute.For<IPluginInstaller>();
            var sut = CreateFactory(fileSystem: fileSystem, sharedContext: sharedContext, pluginInstaller: installer);
            await ReloadAll(sut);
            var context = Substitute.For<IPluginModificationContext>();
                
            var result = await sut.InstallPlugin(pluginId, context);
            
            result.HasError.Should().BeTrue();
            result.Exception.Should()
                .BeOfType<InvalidOperationException>()
                .Which.Message.Should().Contain($"Unable to stream plugin {pluginId} to offline cache");
            await installer.DidNotReceiveWithAnyArgs()
                .InstallFromFolder(default, default, null!);
        }

        [Fact]
        public async Task ShouldInstallExtractedPluginUsingProvidedContext()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            sharedContext
                .ExtractPluginStreamToOfflineCache(Arg.Any<Stream>(), pluginId, Arg.Any<CancellationToken>())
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
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            sharedContext
                .ExtractPluginStreamToOfflineCache(Arg.Any<Stream>(), pluginId, Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var installation = Substitute.For<IPluginInstallation>();
            var expected = new MayError<IPluginInstallation>(installation);
            var installer = Substitute.For<IPluginInstaller>();
            installer
                .InstallFromFolder(pluginPath, pluginId, Arg.Any<IPluginModificationContext>(), Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(fileSystem: fileSystem, sharedContext: sharedContext, pluginInstaller: installer);
            await ReloadAll(sut);
            var context = Substitute.For<IPluginModificationContext>();

            var result = await sut.InstallPlugin(pluginId, context);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldReturnInstallationFailure()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var pluginPath = PluginLocation.ChildPath("extracted-plugin");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sharedContext = Substitute.For<ISharedPluginContext>();
            sharedContext
                .ExtractPluginStreamToOfflineCache(Arg.Any<Stream>(), pluginId, Arg.Any<CancellationToken>())
                .Returns(pluginPath);

            var exception = new InvalidOperationException("Installation failed");
            var expected = new MayError<IPluginInstallation>(exception);
            var installer = Substitute.For<IPluginInstaller>();
            installer
                .InstallFromFolder(Arg.Any<FileSystemPath>(), pluginId, Arg.Any<IPluginModificationContext>(), Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(fileSystem: fileSystem, sharedContext: sharedContext, pluginInstaller: installer);

            await ReloadAll(sut);
            var context = Substitute.For<IPluginModificationContext>();
                
            var result = await sut.InstallPlugin(pluginId, context);
            
            result.Should().BeSameAs(expected);
        }
    }
    
    public class GetManifest
    {
        [Fact]
        public async Task ShouldReturnManifestAssociatedWithRequestedPlugin()
        {
            var firstPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = PluginSourceTestHelpers.CreatePluginId("plugin.second", "2.0.0");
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
        public async Task ShouldThrowPluginNotFoundWhenPluginDoesNotExist()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory();

            var act = () => sut.GetManifest(pluginId);

            await act.Should().ThrowAsync<PluginNotFoundException>();
        }
        
        [Fact]
        public async Task ShouldThrowPluginNotFoundAfterPluginIsRemovedByReload()
        {
            var pluginId = PluginSourceTestHelpers.CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);
            fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([]);
            await ReloadAll(sut);

            var act = () => sut.GetManifest(pluginId);
            await act.Should().ThrowAsync<PluginNotFoundException>();
        }
    }
    
    private const string TestSourceName = "Local Plugins";

    private static readonly FileSystemPath PluginLocation =
        DataLocations.LocalDataFolder.ChildPath("LocalPlugins");

    private static FileSystemPath CreatePackagePath(string filename)
        => PluginLocation.ChildPath(filename);

    private static FileSystemPath CreatePackagePath(VersionedPluginId plugin)
        => CreatePackagePath($"{plugin.Name}-{plugin.Version}.plpkg");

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

    private static TestPackage CreatePackageWithoutManifest(string filename)
        => new(CreatePackagePath(filename), CreateEmptyArchive());

    private static byte[] CreateEmptyArchive()
    {
        using var stream = new MemoryStream();
        using (var _ = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
        }

        return stream.ToArray();
    }

    private static IFileSystem CreateFileSystem()
    {
        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.EnumerateChildren(PluginLocation, "*.plpkg").Returns([]);
        return fileSystem;
    }

    private static IFileSystem CreateFileSystemWithPlugins(params VersionedPluginId[] plugins)
        => CreateFileSystemWithPackages([
            .. plugins.Select(plugin => CreatePackage(CreatePackagePath(plugin), PluginSourceTestHelpers.CreateManifestJson(plugin)))
        ]);

    private static IFileSystem CreateFileSystemWithPackages(
        params TestPackage[] packages)
    {
        var fileSystem = CreateFileSystem();
        fileSystem
            .EnumerateChildren(PluginLocation, "*.plpkg")
            .Returns([.. packages.Select(package => package.Path)]);

        foreach (var package in packages)
        {
            fileSystem
                .OpenRead(package.Path)
                .Returns(_ => new MemoryStream(package.Contents, writable: false));
        }

        return fileSystem;
    }

    private static async Task<List<VersionedPluginId>> ReloadAll(LocalFolderSource sut, CancellationToken cancellationToken = default)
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
        return new LocalFolderSource(
            name,
            path ?? PluginLocation,
            fileSystem ?? CreateFileSystem(),
            handler ?? Substitute.For<IExceptionHandler>(),
            pluginInstaller ?? Substitute.For<IPluginInstaller>(),
            sharedContext ?? Substitute.For<ISharedPluginContext>(),
            logger ?? Substitute.For<ILogger<LocalFolderSource>>());
    }
}