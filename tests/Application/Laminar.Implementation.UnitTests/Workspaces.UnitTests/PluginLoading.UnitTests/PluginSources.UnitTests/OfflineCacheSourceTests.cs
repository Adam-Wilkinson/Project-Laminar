using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.DataManagement;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading.PluginSources;
using Microsoft.Extensions.Logging;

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
        public async Task ShouldCreateOfflineCacheDirectoryWhenItDoesNotExist()
        {
            var fileSystem = CreateFileSystem(false, false);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            fileSystem.Received(1).CreateDirectory(OfflineCacheLocation);
        }

        [Fact]
        public async Task ShouldNotCreateOfflineCacheDirectoryWhenItAlreadyExists()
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
        public async Task ShouldReturnPluginsFromOfflineCache()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldReturnMultiplePluginVersions()
        {
            var firstPlugin = CreatePluginId("plugin.test", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.test", "2.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().BeEquivalentTo([firstPlugin, secondPlugin]);
        }

        [Fact]
        public async Task ShouldReturnPluginsFromMultiplePluginDirectories()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin, secondPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().BeEquivalentTo([firstPlugin, secondPlugin]);
        }

        [Fact]
        public async Task ShouldIgnoreFilesInOfflineCacheDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateStructuredFileSystemWithPlugins([pluginId], rootFiles: ["readme.txt"]);

            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldIgnoreFilesInsidePluginDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateStructuredFileSystemWithPlugins([pluginId], pluginFiles: ["readme.txt"]);

            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().ContainSingle().Which.Should().Be(pluginId);
        }

        [Fact]
        public async Task ShouldIgnoreDirectoriesWithInvalidVersions()
        {
            var fileSystem = CreateStructuredFileSystemWithPlugins([], invalidVersionDirectories: ["invalid-version", "not-a-version"]);

            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await ReloadAll(sut);

            result.Should().BeEmpty();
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
        public async Task ShouldExposeDiscoveredPluginsImmediately()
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
        public async Task ShouldExposeNewPluginsDuringSubsequentReload()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var fileSystem = CreateFileSystemWithPlugins(firstPlugin);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.Plugins.Should().ContainSingle().Which.Should().Be(firstPlugin);

            fileSystem.EnumerateChildren(OfflineCacheLocation).Returns(GetPluginFolders(secondPlugin));
            fileSystem.IsDirectory(OfflineCacheLocation.ChildPath(secondPlugin.Name)).Returns(true);
            
            fileSystem.EnumerateChildren(PluginPath(secondPlugin.Name)).Returns(GetVersionFolders(secondPlugin));
            fileSystem
                .IsDirectory(OfflineCacheLocation.ChildPath(secondPlugin.Name).ChildPath(secondPlugin.Version.ToString()))
                .Returns(true);
            
            var enumerator = sut.Reload().GetAsyncEnumerator();

            try
            {
                (await enumerator.MoveNextAsync()).Should().BeTrue();

                sut.Plugins.Should().ContainSingle().Which.Should().Be(secondPlugin);
            }
            finally
            {
                await enumerator.DisposeAsync();
            }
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
            cancellationTokenSource.Cancel();

            var act = () => ReloadAll(sut, cancellationTokenSource.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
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
        public async Task ShouldReturnFalseAfterPluginIsRemovedByReload()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystemWithPlugins(pluginId);
            var sut = CreateFactory(fileSystem: fileSystem);

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeTrue();

            fileSystem.EnumerateChildren(OfflineCacheLocation).Returns([]);

            await ReloadAll(sut);

            sut.HasPlugin(pluginId).Should().BeFalse();
        }
    }

    public class InstallPlugin
    {
        [Fact]
        public async Task ShouldDelegateInstallationToPluginInstaller()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var context = Substitute.For<IPluginModificationContext>();
            var installer = Substitute.For<IPluginInstaller>();
            var sut = CreateFactory(pluginInstaller: installer);

            await sut.InstallPlugin(pluginId, context);

            await installer.Received(1).InstallFromFolder(
                PluginPath(pluginId.Name).ChildPath(pluginId.Version.ToString()),
                pluginId,
                context,
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldPassCancellationTokenToPluginInstaller()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var context = Substitute.For<IPluginModificationContext>();
            var installer = Substitute.For<IPluginInstaller>();
            var sut = CreateFactory(pluginInstaller: installer);

            using var cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cancellationTokenSource.Token;

            await sut.InstallPlugin(pluginId, context, cancellationToken);

            await installer.Received(1).InstallFromFolder(Arg.Any<FileSystemPath>(), pluginId, context, cancellationToken);
        }

        [Fact]
        public async Task ShouldReturnInstallationResult()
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
        public async Task ShouldReturnInstallationFailure()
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
        public async Task ShouldOpenManifestFromCorrectPluginDirectory()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var fileSystem = CreateFileSystem();

            fileSystem.OpenRead(Arg.Any<FileSystemPath>()).Returns(new MemoryStream());

            var sut = CreateFactory(fileSystem: fileSystem);

            var act = () => sut.GetManifest(pluginId);

            await act.Should().ThrowAsync<Exception>();

            fileSystem.Received(1).OpenRead(PluginPath(pluginId.Name)
                    .ChildPath(pluginId.Version.ToString())
                    .ChildPath("manifest.json"));
        }
    }
    
    private static readonly FileSystemPath OfflineCacheLocation = DataLocations.LocalDataFolder.ChildPath("Plugins");

    private static FileSystemPath PluginPath(string pluginName) => OfflineCacheLocation.ChildPath(pluginName);

    private static VersionedPluginId CreatePluginId(string name, string version) => new(name, new SemanticVersion(version));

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

    private static IEnumerable<FileSystemPath> GetVersionFolders(VersionedPluginId plugin) 
        => [PluginPath(plugin.Name).ChildPath(plugin.Version.ToString())];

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