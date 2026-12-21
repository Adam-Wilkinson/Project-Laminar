using System.Reflection;
using Laminar.Contracts.Base;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading;
using Laminar.PluginFramework.Registration;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests;

public class PluginInstallerTests
{
    private const string PluginId = "plugin.test";
    private const string PluginVersion = "1.0.0";
    private const string ManifestFileName = "manifest.json";
    private static readonly VersionedPluginId TestPluginId = new(PluginId, new SemanticVersion(PluginVersion));
    
    public class InstallFromFolder
    {
        [Fact]
        public async Task ShouldReturnErrorWhenManifestDoesNotExist()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, manifestExists: false);
            var sut = CreateFactory(fileSystem: fileSystem);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>()
                .Which.Message.Should().Be("Could not find plugin manifest");
        }

        [Fact]
        public async Task ShouldThrowWhenCancellationIsRequestedAfterOpeningManifest()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var sut = CreateFactory(fileSystem: fileSystem);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            var action = () => CallInstallFromFolder(
                sut,
                pluginPath: pluginPath,
                cancellationToken: cancellation.Token);

            await action.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task ShouldReturnInstallationWithCorrectPluginId()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ValidPlugin));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath);

            result.HasError.Should().BeFalse();
            result.Result.PluginId.Should().Be(TestPluginId);

            await result.Result.DisposeAsync();
        }

        [Fact]
        public async Task ShouldRegisterPluginImplementations()
        {
            ValidPlugin.RegistrationCount = 0;

            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ValidPlugin));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath);

            result.HasError.Should().BeFalse();
            ValidPlugin.RegistrationCount.Should().Be(1);

            await result.Result.DisposeAsync();
        }

        [Fact]
        public async Task ShouldIgnoreTypesThatDoNotImplementIPlugin()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(string));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            var host = CreateHost();

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>();

            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldIgnoreAbstractPluginTypes()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(AbstractPlugin));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            var host = CreateHost();

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>();

            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldIgnorePluginTypesWithoutPublicParameterlessConstructor()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(PluginWithoutParameterlessConstructor));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            var host = CreateHost();

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>();

            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldIgnoreOpenGenericPluginTypes()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(GenericPlugin<>));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            var host = CreateHost();

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>();

            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldDisposeInstallationWhenAssemblyScanningFails()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var exception = new ReflectionTypeLoadException([], [new InvalidOperationException("Assembly loading failed")]);
            var scanner = Substitute.For<IAssemblyTypeScanner>();
            scanner.GetTypes(Arg.Any<Assembly>()).Returns(_ => throw exception);

            var host = CreateHost();
            var context = CreateContext(host);
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, context, pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeSameAs(exception);
            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldDisposeInstallationWhenPluginConstructionFails()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ThrowingPlugin));
            var host = CreateHost();
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<TargetInvocationException>();
            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldDisposeInstallationWhenPluginRegistrationFails()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(RegistrationFailingPlugin));
            var host = CreateHost();
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("Registration failed");
            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldReturnErrorWhenNoImplementationsAreFound()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(string), typeof(AbstractPlugin));
            var host = CreateHost();
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Contain("has no implementation");
            await host.Received(1).DisposeAsync();
        }

        [Fact]
        public async Task ShouldNotDisposeInstallationWhenSuccessful()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ValidPlugin));
            var host = CreateHost();
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, CreateContext(host), pluginPath);

            result.HasError.Should().BeFalse();
            await host.DidNotReceive().DisposeAsync();

            await result.Result.DisposeAsync();
        }

        [Fact]
        public async Task ShouldPropagateUnexpectedAssemblyScanningException()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var exception = new InvalidOperationException("Scanner failed");
            var scanner = Substitute.For<IAssemblyTypeScanner>();
            scanner.GetTypes(Arg.Any<Assembly>()).Returns(_ => throw exception);

            var host = CreateHost();
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var action = () => CallInstallFromFolder(sut, CreateContext(host), pluginPath);
            
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("Scanner failed");

            await host.DidNotReceive().DisposeAsync();
        }
    }
    
    public class InstallFromArchive
    {
        [Fact]
        public async Task ShouldExtractArchiveToPluginCacheLocation()
        {
            var cacheLocation = new FileSystemPath("/plugin-cache");
            var sharedContext = CreateSharedContext(cacheLocation);
            var pluginPath = cacheLocation
                .ChildPath(TestPluginId.Name)
                .ChildPath(TestPluginId.Version.ToString());

            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            fileSystem
                .ExtractZipToDirectoryAsync(Arg.Any<Stream>(), Arg.Any<FileSystemPath>(), Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);

            var sut = CreateFactory(
                fileSystem: fileSystem,
                assemblyTypeScanner: CreateScanner(typeof(ValidPlugin)),
                sharedContext: sharedContext);

            using var archive = new MemoryStream();

            var result = await sut.InstallFromArchive(
                archive,
                TestPluginId,
                CreateContext(),
                CancellationToken.None);

            await fileSystem.Received(1).ExtractZipToDirectoryAsync(
                archive,
                pluginPath,
                CancellationToken.None);

            result.HasError.Should().BeFalse();

            await result.Result.DisposeAsync();
        }

        [Fact]
        public async Task ShouldPassCancellationTokenToExtraction()
        {
            var cacheLocation = new FileSystemPath("/plugin-cache");
            var fileSystem = Substitute.For<IFileSystem>();
            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: CreateSharedContext(cacheLocation));

            using var archive = new MemoryStream();
            using var cancellation = new CancellationTokenSource();

            await sut.InstallFromArchive(
                archive,
                TestPluginId,
                CreateContext(),
                cancellation.Token);

            await fileSystem.Received(1).ExtractZipToDirectoryAsync(
                archive,
                cacheLocation
                    .ChildPath(TestPluginId.Name)
                    .ChildPath(TestPluginId.Version.ToString()),
                cancellation.Token);
        }

        [Fact]
        public async Task ShouldInstallExtractedPlugin()
        {
            var cacheLocation = new FileSystemPath("/plugin-cache");
            var pluginPath = cacheLocation
                .ChildPath(TestPluginId.Name)
                .ChildPath(TestPluginId.Version.ToString());

            var fileSystem = CreateFileSystem(
                pluginPath,
                CreateManifest());

            fileSystem.ExtractZipToDirectoryAsync(
                    Arg.Any<Stream>(),
                    Arg.Any<FileSystemPath>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);

            var scanner = CreateScanner(typeof(ValidPlugin));
            var host = CreateHost();

            var sut = CreateFactory(
                fileSystem: fileSystem,
                assemblyTypeScanner: scanner,
                sharedContext: CreateSharedContext(cacheLocation));

            using var archive = new MemoryStream();

            var result = await sut.InstallFromArchive(
                archive,
                TestPluginId,
                CreateContext(host),
                CancellationToken.None);

            result.Result.Should().NotBeNull();
            result.Result.PluginId.Should().Be(TestPluginId);

            scanner.Received(1).GetTypes(Arg.Any<Assembly>());

            await host.DidNotReceive().DisposeAsync();

            await result.Result.DisposeAsync();
        }

        [Fact]
        public async Task ShouldPropagateExtractionException()
        {
            var exception = new InvalidOperationException("Extraction failed");
            var fileSystem = Substitute.For<IFileSystem>();

            fileSystem.ExtractZipToDirectoryAsync(
                    Arg.Any<Stream>(),
                    Arg.Any<FileSystemPath>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.FromException(exception));

            var sut = CreateFactory(
                fileSystem: fileSystem,
                sharedContext: CreateSharedContext());

            using var archive = new MemoryStream();

            var action = () => sut.InstallFromArchive(
                archive,
                TestPluginId,
                CreateContext(),
                CancellationToken.None);

            await action.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Extraction failed");
        }
    }


    private static PluginInstaller CreateFactory(
        IFileSystem? fileSystem = null,
        IAssemblyTypeScanner? assemblyTypeScanner = null,
        ISharedPluginContext? sharedContext = null,
        ILogger<PluginInstaller>? logger = null)
    {
        return new PluginInstaller(
            fileSystem ?? Substitute.For<IFileSystem>(),
            assemblyTypeScanner ?? Substitute.For<IAssemblyTypeScanner>(),
            sharedContext ?? Substitute.For<ISharedPluginContext>(),
            logger ?? Substitute.For<ILogger<PluginInstaller>>());
    }

    private static FileSystemPath CreatePluginPath() 
        => new(Path.GetDirectoryName(typeof(PluginInstallerTests).Assembly.Location)!);

    private static FileSystemPath CreateEntrypointPath() 
        => CreatePluginPath().ChildPath(Path.GetFileName(typeof(PluginInstallerTests).Assembly.Location));

    private static IPluginModificationContext CreateContext(ILifetimeControlledPluginHost? host = null)
    {
        var context = Substitute.For<IPluginModificationContext>();
        context.GetHost(TestPluginId).Returns(host ?? CreateHost());
        return context;
    }

    private static ILifetimeControlledPluginHost CreateHost()
    {
        var host = Substitute.For<ILifetimeControlledPluginHost>();
        host.DisposeAsync().Returns(ValueTask.CompletedTask);
        return host;
    }

    private static ISharedPluginContext CreateSharedContext(FileSystemPath? offlineCacheLocation = null)
    {
        var context = Substitute.For<ISharedPluginContext>();
        context.OfflineCacheLocation.Returns(offlineCacheLocation ?? new FileSystemPath("/plugin-cache"));
        return context;
    }

    private static MemoryStream CreateManifest(string? entrypoint = null)
    {
        var json = $$"""
        {
            "id": "basic-functionality",
            "version": "0.3",
            "description": {
                "en": "Test plugin"
            },
            "supported_platforms": [
                "Windows",
                "MacOS",
                "Linux"
            ],
            "user_friendly_name": {
                "en": "Test Plugin"
            },
            "entrypoint": "{{entrypoint ?? Path.GetFileName(typeof(PluginInstallerTests).Assembly.Location)}}"
        }
        """;

        return new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
    }

    private static IFileSystem CreateFileSystem(
        FileSystemPath pluginPath,
        Stream? manifest = null,
        bool manifestExists = true)
    {
        var fileSystem = Substitute.For<IFileSystem>();
        var manifestPath = pluginPath.ChildPath(ManifestFileName);

        fileSystem.Exists(manifestPath).Returns(manifestExists);

        if (manifest is not null)
            fileSystem.OpenRead(manifestPath).Returns(manifest);

        return fileSystem;
    }
    
    private static async Task<MayError<IPluginInstallation>> CallInstallFromFolder(
        PluginInstaller sut,
        IPluginModificationContext? context = null,
        FileSystemPath? pluginPath = null,
        CancellationToken cancellationToken = default)
    {
        return await sut.InstallFromFolder(
            pluginPath ?? CreatePluginPath(),
            TestPluginId,
            context ?? CreateContext(),
            cancellationToken);
    }

    private static IAssemblyTypeScanner CreateScanner(
        params Type[] types)
    {
        var scanner = Substitute.For<IAssemblyTypeScanner>();
        scanner.GetTypes(Arg.Any<Assembly>()).Returns(types);
        return scanner;
    }

    private static void ConfigureSuccessfulInstallation(
        IFileSystem fileSystem,
        FileSystemPath pluginPath)
    {
        fileSystem.Exists(pluginPath.ChildPath(ManifestFileName))
            .Returns(true);

        fileSystem.OpenRead(pluginPath.ChildPath(ManifestFileName))
            .Returns(CreateManifest());
    }
    
    public class ValidPlugin : IPlugin
    {
        public static int RegistrationCount { get; set; }

        public void Register(IPluginHost host)
        {
            RegistrationCount++;
        }
    }

    public abstract class AbstractPlugin : IPlugin
    {
        public abstract void Register(IPluginHost host);
    }

    public class PluginWithoutParameterlessConstructor : IPlugin
    {
        public PluginWithoutParameterlessConstructor(string value)
        {
        }

        public void Register(IPluginHost host)
        {
        }
    }

    public class GenericPlugin<T> : IPlugin
    {
        public void Register(IPluginHost host)
        {
        }
    }

    public class ThrowingPlugin : IPlugin
    {
        public ThrowingPlugin()
        {
            throw new InvalidOperationException("Constructor failed");
        }

        public void Register(IPluginHost host)
        {
        }
    }

    public class RegistrationFailingPlugin : IPlugin
    {
        public void Register(IPluginHost host)
        {
            throw new InvalidOperationException("Registration failed");
        }
    }

}