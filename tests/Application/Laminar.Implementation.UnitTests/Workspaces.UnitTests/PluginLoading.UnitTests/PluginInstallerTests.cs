using System.Collections.Concurrent;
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

public static class PluginInstallerTests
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
        public async Task ShouldThrowWhenCancellationIsRequestedBeforeManifestParsing()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var sut = CreateFactory(fileSystem: fileSystem);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            var cancellationToken = cancellation.Token;
            var action = () => CallInstallFromFolder(
                sut,
                pluginPath: pluginPath,
                cancellationToken: cancellationToken);

            await action.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task ShouldReturnInstallationWithRequestedPluginId()
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ValidPlugin));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath);

            result.HasError.Should().BeFalse();
            await using var installation = result.Result;
            installation.PluginId.Should().Be(TestPluginId);
        }

        [Fact]
        public async Task ShouldRegisterDiscoveredPluginImplementations()
        {
            var testId = PluginInstanceRegistry.GetTestId();
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(typeof(ValidPlugin));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            await using var host = CreateHost();
            var context = CreateContext(host);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath, context: context);

            await using var installation = result.Result;
            result.HasError.Should().BeFalse();
            PluginInstanceRegistry.Get<ValidPlugin>(testId)?.Host.Should().Be(host);
        }
        
        [Fact]
        public async Task ShouldRegisterAllDiscoveredPluginImplementations()
        {
            var testId = PluginInstanceRegistry.GetTestId();

            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner( typeof(MultipleValidPluginA), typeof(MultipleValidPluginB));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            await using var host = CreateHost();
            var context = CreateContext(host);

            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath, context: context);

            await using var _ = result.Result;
            result.HasError.Should().BeFalse();
            PluginInstanceRegistry.Get<MultipleValidPluginA>(testId)?.Host.Should().Be(host);
            PluginInstanceRegistry.Get<MultipleValidPluginB>(testId)?.Host.Should().Be(host);
        }
        
        [Fact]
        public async Task ShouldRegisterValidPluginsAndIgnoreInvalidTypes()
        {
            var testId = PluginInstanceRegistry.GetTestId();

            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner( typeof(ValidPlugin), typeof(string), typeof(AbstractPlugin), typeof(PluginWithoutParameterlessConstructor));
            var sut = CreateFactory(fileSystem: fileSystem, assemblyTypeScanner: scanner);
            await using var host = CreateHost();
            var context = CreateContext(host);
            
            var result = await CallInstallFromFolder(sut, pluginPath: pluginPath, context: context);

            await using var _ = result.Result;
            result.HasError.Should().BeFalse();
            PluginInstanceRegistry.Get<ValidPlugin>(testId)?.Host.Should().Be(host);
        }
        
        [Theory]
        [InlineData(typeof(string))]
        [InlineData(typeof(AbstractPlugin))]
        [InlineData(typeof(PluginWithoutParameterlessConstructor))]
        [InlineData(typeof(GenericPlugin<>))]
        public async Task ShouldIgnoreTypesThatCannotBeInstantiatedAsPlugins(Type type)
        {
            var pluginPath = CreatePluginPath();
            var fileSystem = CreateFileSystem(pluginPath, CreateManifest());
            var scanner = CreateScanner(type);
            var host = CreateHost();
            var sut = CreateFactory(
                fileSystem: fileSystem,
                assemblyTypeScanner: scanner);

            var result = await CallInstallFromFolder(
                sut,
                CreateContext(host),
                pluginPath);

            result.HasError.Should().BeTrue();
            result.Exception.Should().BeOfType<InvalidOperationException>()
                .Which.Message.Should().Contain("has no implementation");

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
        public async Task ShouldReturnErrorWhenAssemblyContainsNoValidPluginImplementations()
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

            await using var _ = result.Result;
            result.HasError.Should().BeFalse();
            await host.DidNotReceive().DisposeAsync();
        }

        [Fact]
        public async Task ShouldDisposeInstallationAndPropagateUnexpectedAssemblyScanningException()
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
            await host.Received().DisposeAsync();
        }
        
        [Fact]
        public async Task ShouldPropagateManifestParsingException()
        {
            var pluginPath = CreatePluginPath();
            var malformedManifest = new MemoryStream( [.. "{ invalid json }"u8]);
            var fileSystem = CreateFileSystem(pluginPath, malformedManifest);
            var sut = CreateFactory(fileSystem: fileSystem);

            var action = () => CallInstallFromFolder(sut, pluginPath: pluginPath);

            await action.Should().ThrowAsync<Exception>();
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

    private static IPluginModificationContext CreateContext(ILifetimeControlledPluginHost? host = null)
    {
        var context = Substitute.For<IPluginModificationContext>();
        host ??= CreateHost();
        context.GetHost(TestPluginId).Returns(host);
        return context;
    }

    private static ILifetimeControlledPluginHost CreateHost()
    {
        var host = Substitute.For<ILifetimeControlledPluginHost>();
        host.DisposeAsync().Returns(ValueTask.CompletedTask);
        return host;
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
    
    private class ValidPlugin : ValidPluginBase
    {
        public ValidPlugin()
        {
            PluginInstanceRegistry.Register(this);
        }
    }

    private class MultipleValidPluginA : ValidPluginBase
    {
        public MultipleValidPluginA()
        {
            PluginInstanceRegistry.Register(this);
        }
    }

    private class MultipleValidPluginB : ValidPluginBase
    {
        public MultipleValidPluginB()
        {
            PluginInstanceRegistry.Register(this);
        }
    }

    private class ValidPluginBase : IPlugin
    {
        public IPluginHost? Host { get; private set; }
        
        public void Register(IPluginHost host)
        {
            Host = host;
        }
    }

    private abstract class AbstractPlugin : IPlugin
    {
        public abstract void Register(IPluginHost host);
    }

    private class PluginWithoutParameterlessConstructor : IPlugin
    {
        // ReSharper disable once UnusedParameter.Local
        public PluginWithoutParameterlessConstructor(string name)
        {
        }

        public void Register(IPluginHost host)
        {
        }
    }

    // ReSharper disable once UnusedTypeParameter
    private class GenericPlugin<T> : IPlugin
    {
        public void Register(IPluginHost host)
        {
        }
    }

    private class ThrowingPlugin : IPlugin
    {
        public ThrowingPlugin()
        {
            throw new InvalidOperationException("Constructor failed");
        }

        public void Register(IPluginHost host)
        {
        }
    }

    private class RegistrationFailingPlugin : IPlugin
    {
        public void Register(IPluginHost host)
        {
            throw new InvalidOperationException("Registration failed");
        }
    }
    
    private static class PluginInstanceRegistry
    {
        private static readonly AsyncLocal<TestIdScope?> CurrentScope = new();

        private static readonly ConcurrentDictionary<(TestIdScope, Type), object> Instances = new();

        public static TestIdScope GetTestId()
        {
            var previousScope = CurrentScope.Value;
            var scope = new TestIdScope(previousScope);

            CurrentScope.Value = scope;

            return scope;
        }

        public static void Register<T>(T instance) where T : class
        {
            if (CurrentScope.Value is { } scope)
            {
                Instances[(scope, typeof(T))] = instance;
            }
        }

        public static T? Get<T>(TestIdScope testId) where T : class 
            => Instances.TryGetValue((testId, typeof(T)), out var instance) ? (T)instance : null;

        public sealed class TestIdScope(TestIdScope? previousScope) : IDisposable
        {
            public void Dispose()
            {
                foreach (var key in Instances.Keys.Where(x => ReferenceEquals(x.Item1, this)))
                    Instances.TryRemove(key, out _);

                CurrentScope.Value = previousScope;
            }
        }
    }
}