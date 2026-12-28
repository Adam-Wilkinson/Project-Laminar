using System.Text;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.DataManagement;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading.PluginSources;
using Microsoft.Extensions.Logging;
using static Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests.PluginSources.UnitTests.PluginSourceTestHelpers;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests.PluginSources.UnitTests;

public static class OfflineCacheSourceTests
{
    public class Constructor
    {
        [Fact]
        public void ShouldExposeName()
        {
            var sut = CreateFactory();

            sut.Name.Should().Be("Offline Cache");
        }
    }

    public class Reload
    {
        [Fact]
        public async Task ShouldCreateOfflineCacheDirectoryWhenItDoesNotExist()
        {
            var fileSystem = CreateFileSystem(false, false);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            fileSystem.Received(1).CreateDirectory(OfflineCacheLocation);
        }

        [Fact]
        public async Task ShouldReuseExistingOfflineCacheDirectory()
        {
            var fileSystem = CreateFileSystem(directoryExists: true);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            fileSystem.DidNotReceive().CreateDirectory(OfflineCacheLocation);
        }

        [Fact]
        public async Task ShouldThrowWhenOfflineCacheLocationIsAFile()
        {
            var fileSystem = CreateFileSystem(
                directoryExists: false,
                locationExists: true);

            var sut = CreateFactory(fileSystem: fileSystem);

            var act = () => ReloadAll(sut);

            await act.Should().ThrowAsync<DirectoryNotFoundException>().WithMessage("*Could not create offline cache*");
        }

        [Fact]
        public async Task ShouldDiscoverAllValidPluginVersionsFromCache()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.first", "2.0.0");
            var thirdPlugin = CreatePluginId("plugin.second", "1.0.0");
            var fileSystem = CreateStructuredFileSystemWithPlugins(
                [firstPlugin, secondPlugin, thirdPlugin],
                rootFiles: ["readme.txt"],
                pluginFiles: ["readme.txt"]);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().Equal(firstPlugin, secondPlugin, thirdPlugin);
        }
        
        [Fact]
        public async Task ShouldSkipDuplicatePluginIdsDuringReload()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            fileSystem.EnumerateChildren(OfflineCacheLocation)
                .Returns([
                    PluginPath(pluginId.Name),
                    PluginPath(pluginId.Name)
                ]);

            var sut = CreateFactory(fileSystem: fileSystem);
            var result = await ReloadAll(sut);
            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldClearPreviouslyLoadedPluginsWhenReloadStarts()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(pluginId);

            fileSystem.EnumerateChildren(OfflineCacheLocation).Returns([]);

            await ReloadAll(sut);

            sut.Plugins.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldUpdatePluginCollectionAsPluginsAreDiscovered()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var enumerator = sut.Reload().GetAsyncEnumerator();

            try
            {
                (await enumerator.MoveNextAsync()).Should().BeTrue();
                enumerator.Current.Should().Be(firstPlugin);

                sut.Plugins.Should().Contain(firstPlugin);
                sut.Plugins.Should().NotContain(secondPlugin);

                (await enumerator.MoveNextAsync()).Should().BeTrue();
                enumerator.Current.Should().Be(secondPlugin);

                sut.Plugins.Should().Contain(firstPlugin);
                sut.Plugins.Should().Contain(secondPlugin);
            }
            finally
            {
                await enumerator.DisposeAsync();
            }
        }
        
        [Fact]
        public async Task ShouldKeepPluginsDiscoveredBeforeCancellation()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            using var cancellationTokenSource = new CancellationTokenSource();

            await using var enumerator = sut.Reload(cancellationTokenSource.Token)
                .GetAsyncEnumerator(cancellationTokenSource.Token);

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

            var token = cancellationTokenSource.Token;
            var act = () => ReloadAll(sut, token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
    }

    public class HasPlugin
    {
        [Fact]
        public async Task ShouldReturnTrueForDiscoveredPlugins()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory(fileSystem: CreateFileSystemWithPlugins(pluginId));

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeTrue();
        }

        [Fact]
        public void ShouldReturnFalseForUndiscoveredPlugins()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var sut = CreateFactory();

            sut.HasPlugin(pluginId).Should().BeFalse();
        }
    }

    public class InstallPlugin
    {
        [Fact]
        public async Task ShouldInstallPluginFromItsVersionedCacheDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var context = Substitute.For<IPluginModificationContext>();
            var installer = Substitute.For<IPluginInstaller>();
            var sut = CreateFactory(pluginInstaller: installer);

            using var cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cancellationTokenSource.Token;

            await sut.InstallPlugin(pluginId, context, cancellationToken);

            await installer.Received(1).InstallFromFolder(
                PluginPath(pluginId.Name).ChildPath(pluginId.Version.ToString()),
                pluginId,
                context,
                cancellationToken);
        }

        [Fact]
        public async Task ShouldReturnInstallerResultWhenInstallationSucceeds()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var context = Substitute.For<IPluginModificationContext>();
            var installation = Substitute.For<IPluginInstallation>();
            var expected = new MayError<IPluginInstallation>(installation);

            var installer = Substitute.For<IPluginInstaller>();
            installer
                .InstallFromFolder(Arg.Any<FileSystemPath>(), pluginId, context, Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(pluginInstaller: installer);

            var result = await sut.InstallPlugin(pluginId, context);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldReturnInstallerResultWhenInstallationFails()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var context = Substitute.For<IPluginModificationContext>();
            var exception = new InvalidOperationException("Installation failed");
            var expected = new MayError<IPluginInstallation>(exception);

            var installer = Substitute.For<IPluginInstaller>();
            installer
                .InstallFromFolder(Arg.Any<FileSystemPath>(), pluginId, context, Arg.Any<CancellationToken>())
                .Returns(expected);

            var sut = CreateFactory(pluginInstaller: installer);

            var result = await sut.InstallPlugin(pluginId, context);

            result.Should().BeSameAs(expected);
        }
    }

    public class GetManifest
    {
        [Fact]
        public async Task ShouldLoadManifestFromPluginVersionDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var manifestJson = PluginSourceTestHelpers.CreateManifestJson(pluginId);
            var fileSystem = CreateFileSystem();

            fileSystem.OpenRead(Arg.Any<FileSystemPath>()).Returns(_ => new MemoryStream(
                    Encoding.UTF8.GetBytes(manifestJson)));

            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await sut.GetManifest(pluginId);

            ((string)result.Id).Should().Be(pluginId.Name);
            ((string)result.Version).Should().Be(pluginId.Version.ToString());
            fileSystem.Received(1).OpenRead(
                PluginPath(pluginId.Name).ChildPath(pluginId.Version.ToString()).ChildPath("manifest.json"));
        }
        
        [Fact]
        public async Task ShouldThrowWhenCancellationIsRequestedBeforeLoadingManifest()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystem();
            var sut = CreateFactory(fileSystem: fileSystem);

            using var cancellationTokenSource = new CancellationTokenSource();
            await cancellationTokenSource.CancelAsync();

            var cancellationToken = cancellationTokenSource.Token;
            var act = () => sut.GetManifest(pluginId, cancellationToken);

            await act.Should().ThrowAsync<OperationCanceledException>();

            fileSystem.DidNotReceive().OpenRead(Arg.Any<FileSystemPath>());
        }
    }
    
    private static readonly FileSystemPath OfflineCacheLocation = DataLocations.LocalDataFolder.ChildPath("Plugins");

    private static FileSystemPath PluginPath(string pluginName) => OfflineCacheLocation.ChildPath(pluginName);
    
    private static async Task<List<VersionedPluginId>> ReloadAll(OfflineCacheSource sut, CancellationToken cancellationToken = default)
    {
        var result = new List<VersionedPluginId>();

        await foreach (var plugin in sut.Reload(cancellationToken))
        {
            result.Add(plugin);
        }

        return result;
    }

    private static IEnumerable<FileSystemPath> GetPluginFolders(params VersionedPluginId[] plugins) 
        => plugins.Select(x => PluginPath(x.Name)).Distinct();

    private static IFileSystem CreateFileSystem(bool directoryExists = true, bool locationExists = true)
    {
        var fileSystem = Substitute.For<IFileSystem>();

        fileSystem.Exists(OfflineCacheLocation).Returns(locationExists);
        fileSystem.IsDirectory(OfflineCacheLocation).Returns(directoryExists);

        fileSystem.EnumerateChildren(OfflineCacheLocation).Returns([]);

        return fileSystem;
    }

    private static IFileSystem CreateFileSystemWithPlugins(params VersionedPluginId[] plugins) 
        => CreateStructuredFileSystemWithPlugins(plugins);

    private static IFileSystem CreateStructuredFileSystemWithPlugins(
        VersionedPluginId[] plugins,
        string[]? rootFiles = null,
        string[]? pluginFiles = null,
        string[]? invalidVersionDirectories = null)
    {
        var fileSystem = CreateFileSystem();

        var pluginFolders = GetPluginFolders(plugins)
            .Concat((rootFiles ?? []).Select(x => OfflineCacheLocation.ChildPath(x)))
            .Distinct()
            .ToList();

        fileSystem.EnumerateChildren(OfflineCacheLocation).Returns(pluginFolders);

        foreach (var pluginGroup in plugins.GroupBy(x => x.Name))
        {
            var pluginFolder = PluginPath(pluginGroup.Key);

            var versionFolders = pluginGroup
                .Select(x => pluginFolder.ChildPath(x.Version.ToString()))
                .Concat((invalidVersionDirectories ?? []).Select(pluginFolder.ChildPath))
                .Concat((pluginFiles ?? []).Select(pluginFolder.ChildPath))
                .ToList();

            fileSystem.EnumerateChildren(pluginFolder).Returns(versionFolders);
        }

        foreach (var pluginFolder in pluginFolders)
        {
            fileSystem.IsDirectory(pluginFolder).Returns(
                !(rootFiles ?? []).Any(x => pluginFolder.Equals(OfflineCacheLocation.ChildPath(x))));
        }

        foreach (var plugin in plugins)
        {
            fileSystem.IsDirectory(PluginPath(plugin.Name).ChildPath(plugin.Version.ToString())).Returns(true);
        }

        foreach (var pluginGroup in plugins.GroupBy(x => x.Name))
        {
            foreach (var invalidVersion in invalidVersionDirectories ?? [])
            {
                fileSystem.IsDirectory(PluginPath(pluginGroup.Key).ChildPath(invalidVersion)).Returns(true);
            }
        }

        return fileSystem;
    }

    private static OfflineCacheSource CreateFactory(
        IFileSystem? fileSystem = null,
        ISharedPluginContext? sharedContext = null,
        IPluginInstaller? pluginInstaller = null,
        ILogger<OfflineCacheSource>? logger = null)
    {
        fileSystem ??= CreateFileSystem();

        sharedContext ??= Substitute.For<ISharedPluginContext>();
        sharedContext.OfflineCacheLocation.Returns(OfflineCacheLocation);

        pluginInstaller ??= Substitute.For<IPluginInstaller>();
        logger ??= Substitute.For<ILogger<OfflineCacheSource>>();

        return new OfflineCacheSource(
            fileSystem,
            sharedContext,
            pluginInstaller,
            logger);
    }
}