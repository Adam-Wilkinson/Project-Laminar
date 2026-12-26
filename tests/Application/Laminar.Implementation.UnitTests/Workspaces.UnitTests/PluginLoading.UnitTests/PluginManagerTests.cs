using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Base.UserInterface;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Contracts.Workspaces.PluginLoading;
using Laminar.Domain;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Workspaces.PluginLoading;
using Laminar.Implementation.Workspaces.PluginLoading.Actions;
using Laminar.PluginFramework.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.UnitTests.Workspaces.UnitTests.PluginLoading.UnitTests;

public static class PluginManagerTests
{
    public class Constructor
    {
        [Fact]
        public async Task ShouldInitializeStartupTask()
        {
            var sut = CreateFactory();

            await sut.StartupTask;

            sut.StartupTask.IsCompletedSuccessfully.Should().BeTrue();
        }

        [Fact]
        public async Task ShouldExposeInstalledPlugins()
        {
            var sut = CreateFactory();

            await sut.StartupTask;

            sut.InstalledPlugins.Should().NotBeNull();
        }
    }
    
    public class Startup
    {
        [Fact]
        public async Task ShouldCompleteWhenThereAreNoPersistentPlugins()
        {
            var sut = CreateFactory();

            await sut.StartupTask;

            sut.InstalledPlugins.Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldInstallPluginFromPersistentData()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var installation = CreateInstallation(pluginId);
            var source = CreateSource(pluginId, installation);
            var data = CreatePluginDataPoint(pluginId);
            var library = CreateLibrary(source);
            var sut = CreateFactory(library: library, persistentData: CreatePersistentList(data));

            await sut.StartupTask;

            sut.InstalledPlugins.Should().Contain(pluginId.Name);
            await library.Received(1).GetPluginSourceOrNull(pluginId, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ShouldAddPluginNotFoundNotificationWhenSourceDoesNotExist()
        {
            var pluginId = CreatePluginId("plugin.missing", "1.0.0");
            var library = CreateLibrary();
            var sut = CreateFactory(
                library: library,
                persistentData: CreatePersistentList(CreatePluginDataPoint(pluginId)));

            await sut.StartupTask;

            sut.InstalledPlugins.Should().BeEmpty();

            sut.Notifications.Should().ContainSingle()
                .Which.Should().Match<INotification>(x =>
                    x.Type == NotificationType.RuntimePluginNotFound &&
                    x.Severity == NotificationSeverity.Warning);
        }

        [Fact]
        public async Task ShouldHandleInvalidPluginData()
        {
            var exception = new InvalidOperationException("Invalid plugin data");
            var exceptionHandler = Substitute.For<IExceptionHandler>();
            var data = CreateInvalidPluginDataPoint(exception);

            var sut = CreateFactory(
                exceptionHandler: exceptionHandler,
                persistentData: CreatePersistentList(data));

            await sut.StartupTask;

            await exceptionHandler.Received(1).OnExceptionAsync(exception);
        }

        [Fact]
        public async Task ShouldHandlePluginInstallationFailure()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var exception = new InvalidOperationException("Installation failed");
            var source = CreateFailingSource(pluginId, exception);
            var exceptionHandler = Substitute.For<IExceptionHandler>();

            var sut = CreateFactory(
                library: CreateLibrary(source),
                exceptionHandler: exceptionHandler,
                persistentData: CreatePersistentList(CreatePluginDataPoint(pluginId)));

            await sut.StartupTask;

            sut.InstalledPlugins.Should().BeEmpty();
            await exceptionHandler.Received(1).OnExceptionAsync(exception);
        }

        [Fact]
        public async Task ShouldContinueLoadingPluginsWhenOneFails()
        {
            var firstPlugin = CreatePluginId("plugin.first", "1.0.0");
            var secondPlugin = CreatePluginId("plugin.second", "1.0.0");

            var firstException = new InvalidOperationException("First plugin failed");

            var firstSource = CreateFailingSource(firstPlugin, firstException);
            var secondInstallation = CreateInstallation(secondPlugin);
            var secondSource = CreateSource(secondPlugin, secondInstallation);

            var sut = CreateFactory(
                library: CreateLibrary(firstSource, secondSource),
                persistentData: CreatePersistentList(CreatePluginDataPoint(firstPlugin), CreatePluginDataPoint(secondPlugin)));

            await sut.StartupTask;

            sut.InstalledPlugins.Should().Contain(secondPlugin.Name);
            sut.InstalledPlugins.Should().NotContain(firstPlugin.Name);
        }

        [Fact]
        public async Task ShouldHandleUnexpectedPluginLoadingException()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var exception = new InvalidOperationException("Unexpected error");
            var library = CreateLibrary();
            library.GetPluginSourceOrNull(pluginId, Arg.Any<CancellationToken>())
                .Returns<Task<IPluginSource?>>(_ => throw exception);

            var exceptionHandler = Substitute.For<IExceptionHandler>();
            var sut = CreateFactory(
                library: library,
                exceptionHandler: exceptionHandler,
                persistentData: CreatePersistentList(CreatePluginDataPoint(pluginId)));

            await sut.StartupTask;

            await exceptionHandler.Received(1).OnExceptionAsync(exception);
        }

        [Fact]
        public async Task ShouldRemoveLoadingNotificationAfterPluginInstallation()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var installation = CreateInstallation(pluginId);
            var source = CreateSource(pluginId, installation);

            var sut = CreateFactory(
                library: CreateLibrary(source),
                persistentData: CreatePersistentList(CreatePluginDataPoint(pluginId)));

            await sut.StartupTask;

            sut.Notifications.Should().BeEmpty();
        }
    }
    
    public class EnsurePluginInstalled
    {
        [Fact]
        public async Task ShouldExecuteInstallPluginAction()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var actionScope = Substitute.For<IUserActionScope>();
            actionScope.ExecuteAction(Arg.Any<IUserAction>()).Returns(UserActionResult.Success());

            var sut = CreateFactory(actionScope: actionScope);

            await sut.EnsurePluginInstalled(pluginId);

            await actionScope.Received(1).ExecuteAction(
                Arg.Is<IUserAction>(x => x is InstallPluginAction));
        }

        [Fact]
        public async Task ShouldReturnActionResult()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var expected = UserActionResult.Success();

            var actionScope = Substitute.For<IUserActionScope>();
            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(expected);

            var sut = CreateFactory(actionScope: actionScope);

            var result = await sut.EnsurePluginInstalled(pluginId);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldReturnFailedActionResult()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var expected = UserActionResult.Error(new InvalidOperationException());

            var actionScope = Substitute.For<IUserActionScope>();
            actionScope.ExecuteAction(Arg.Any<IUserAction>()).Returns(expected);

            var sut = CreateFactory(actionScope: actionScope);

            var result = await sut.EnsurePluginInstalled(pluginId);

            result.Should().BeSameAs(expected);
            result.Succeeded.Should().BeFalse();
        }

        [Fact]
        public async Task ShouldClearPersistentDataWhenInstallationSucceeds()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var persistentData = CreatePersistentList();
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(UserActionResult.Success());

            var sut = CreateFactory(
                actionScope: actionScope,
                persistentData: persistentData);

            await sut.EnsurePluginInstalled(pluginId);

            persistentData.Received(1).Clear();
        }

        [Fact]
        public async Task ShouldNotClearPersistentDataWhenInstallationFails()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var persistentData = CreatePersistentList();
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(UserActionResult.Error(new InvalidOperationException()));

            var sut = CreateFactory(
                actionScope: actionScope,
                persistentData: persistentData);

            await sut.EnsurePluginInstalled(pluginId);

            persistentData.DidNotReceive().Clear();
        }

        [Fact]
        public async Task ShouldWaitForStartupBeforeExecutingAction()
        {
            var pluginId = CreatePluginId("plugin.test", "1.0.0");
            var stallingPlugin = CreatePluginId("stallingPlugin", "1.0.0");
            var stallingException = new Exception("Stalling");
            var stallingPluginSource = CreateFailingSource(stallingPlugin, stallingException);
            var stallingExceptionHandler = CreateBlockingExceptionHandler(stallingException, out var stallTask);

            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>()).Returns(UserActionResult.Success());

            var sut = CreateFactory(
                actionScope: actionScope,
                library: CreateLibrary(stallingPluginSource),
                persistentData: CreatePersistentList(CreatePluginDataPoint(stallingPlugin)),
                exceptionHandler: stallingExceptionHandler);

            var operation = sut.EnsurePluginInstalled(pluginId);

            _ = actionScope.DidNotReceive().ExecuteAction(Arg.Any<IUserAction>());

            stallTask.SetResult();

            await operation;

            await actionScope.Received(1).ExecuteAction(Arg.Any<IUserAction>());
        }
    }
    
    public class UninstallPlugin
    {
        private const string PluginId = "plugin.test";

        [Fact]
        public async Task ShouldExecuteUninstallPluginAction()
        {
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(UserActionResult.Success());

            var sut = CreateFactory(actionScope: actionScope);

            await sut.UninstallPlugin(PluginId);

            await actionScope.Received(1).ExecuteAction(
                Arg.Is<IUserAction>(x => x is UninstallPluginAction));
        }

        [Fact]
        public async Task ShouldReturnActionResult()
        {
            var expected = UserActionResult.Success();
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(expected);

            var sut = CreateFactory(actionScope: actionScope);

            var result = await sut.UninstallPlugin(PluginId);

            result.Should().BeSameAs(expected);
        }

        [Fact]
        public async Task ShouldReturnFailedActionResult()
        {
            var expected = UserActionResult.Error(new InvalidOperationException());
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(expected);

            var sut = CreateFactory(actionScope: actionScope);

            var result = await sut.UninstallPlugin(PluginId);

            result.Should().BeSameAs(expected);
            result.Succeeded.Should().BeFalse();
        }

        [Fact]
        public async Task ShouldClearPersistentDataWhenUninstallationSucceeds()
        {
            var persistentData = CreatePersistentList();
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(UserActionResult.Success());

            var sut = CreateFactory(
                actionScope: actionScope,
                persistentData: persistentData);

            await sut.UninstallPlugin(PluginId);

            persistentData.Received(1).Clear();
        }

        [Fact]
        public async Task ShouldNotClearPersistentDataWhenUninstallationFails()
        {
            var persistentData = CreatePersistentList();
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>())
                .Returns(UserActionResult.Error(new InvalidOperationException()));

            var sut = CreateFactory(
                actionScope: actionScope,
                persistentData: persistentData);

            await sut.UninstallPlugin(PluginId);

            persistentData.DidNotReceive().Clear();
        }

        [Fact]
        public async Task ShouldWaitForStartupBeforeExecutingAction()
        {
            var stallingPlugin = CreatePluginId("stalling.test", "1.0.0");
            var stallingException = new Exception("Stalling");
            var stallingPluginSource = CreateFailingSource(stallingPlugin, stallingException);
            var stallingExceptionHandler = CreateBlockingExceptionHandler(stallingException, out var stallTask);
            var actionScope = Substitute.For<IUserActionScope>();

            actionScope.ExecuteAction(Arg.Any<IUserAction>()).Returns(UserActionResult.Success());

            var sut = CreateFactory(
                actionScope: actionScope,
                library: CreateLibrary(stallingPluginSource),
                persistentData: CreatePersistentList(CreatePluginDataPoint(stallingPlugin)),
                exceptionHandler: stallingExceptionHandler);

            var operation = sut.UninstallPlugin(PluginId);

            _ = actionScope.DidNotReceive().ExecuteAction(Arg.Any<IUserAction>());

            stallTask.SetResult();
            await operation;

            await actionScope.Received(1).ExecuteAction(Arg.Any<IUserAction>());
        }
    }
    
    public class CreatePluginModificationScope
    {
        [Fact]
        public async Task ShouldCreatePluginModificationScope()
        {
            var sut = CreateFactory();

            await sut.StartupTask;

            var scope = sut.CreatePluginModificationScope();

            scope.Should().NotBeNull();
            scope.ModificationContext.Should().NotBeNull();

            scope.Dispose();
        }

        [Fact]
        public async Task ShouldReturnNewScopeEachTime()
        {
            var sut = CreateFactory();

            await sut.StartupTask;

            using var first = sut.CreatePluginModificationScope();
            using var second = sut.CreatePluginModificationScope();

            second.Should().NotBeSameAs(first);
            second.ModificationContext.Should().NotBeSameAs(first.ModificationContext);
        }
    }
    
    private static VersionedPluginId CreatePluginId(string name, string version) => new(name, new SemanticVersion(version));

    private static IPluginInstallation CreateInstallation(
        VersionedPluginId pluginId)
    {
        var installation = Substitute.For<IPluginInstallation>();
        installation.PluginId.Returns(pluginId);
        return installation;
    }

    private static IPluginSource CreateSource(
        VersionedPluginId pluginId,
        IPluginInstallation installation)
    {
        var source = Substitute.For<IPluginSource>();

        source
            .InstallPlugin(pluginId, Arg.Any<IPluginModificationContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(installation.AsSuccess()));

        source.Plugins.Returns([pluginId]);
        
        return source;
    }

    private static IPluginSource CreateFailingSource(VersionedPluginId pluginId, Exception exception)
    {
        var source = Substitute.For<IPluginSource>();

        source
            .InstallPlugin(pluginId, Arg.Any<IPluginModificationContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MayError<IPluginInstallation>(exception)));
        
        source.Plugins.Returns([pluginId]);

        return source;
    }
    
    private static IPersistentDataPoint CreatePluginDataPoint(VersionedPluginId pluginId)
    {
        var dictionary = Substitute.For<IPersistentDictionary>();
        var pluginDataPoint = ImplementationMockFactory.CreateDataPoint(pluginId.Name);
        dictionary["plugin"].Returns(pluginDataPoint);
        var versionDataPoint = ImplementationMockFactory.CreateDataPoint(pluginId.Version);
        dictionary["plugin-version"].Returns(versionDataPoint);
        var point = Substitute.For<IPersistentDataPoint>();
        point.GetOrCreateCollection<IPersistentDictionary>().Returns(dictionary);
        return point;
    }
    
    private static IPluginLibrary CreateLibrary(params IPluginSource[] sources)
    {
        var library = Substitute.For<IPluginLibrary>();

        library.GetPluginSourceOrNull(Arg.Any<VersionedPluginId>(), Arg.Any<CancellationToken>())
            .Returns((IPluginSource?)null);
        
        foreach (var source in sources)
        {
            // Configure source lookup for the corresponding plugin IDs.
            foreach (var plugin in source.Plugins)
            {
                library.GetPluginSourceOrNull(plugin, Arg.Any<CancellationToken>()).Returns(source);
            }
        }

        return library;
    }
    
    private static PluginManager CreateFactory(
        IWorkspace? host = null,
        IPersistentList? persistentData = null,
        IPluginLibrary? library = null,
        IEncodableDataFactory? dataFactory = null,
        IExceptionHandler? exceptionHandler = null,
        IServiceProvider? serviceProvider = null,
        IUserActionScope? actionScope = null)
    {
        host ??= Substitute.For<IWorkspace>();
        actionScope ??= Substitute.For<IUserActionScope>();

        host.ActionScope.Returns(actionScope);

        actionScope.AddContextDependency(
                Arg.Any<PluginActionDependencies>())
            .Returns(actionScope);

        var services = new ServiceCollection();

        services.AddSingleton(Substitute.For<ITypeInfoStore>());
        services.AddSingleton(Substitute.For<ISerializer>());
        services.AddSingleton(Substitute.For<IDataInterfaceFactory>());

        serviceProvider ??= services.BuildServiceProvider();

        return new PluginManager(
            host,
            persistentData ?? CreatePersistentList(),
            library ?? CreateLibrary(),
            dataFactory ?? Substitute.For<IEncodableDataFactory>(),
            exceptionHandler ?? Substitute.For<IExceptionHandler>(),
            serviceProvider);
    }

    private static IPersistentDataPoint CreateInvalidPluginDataPoint(
        Exception exception)
    {
        var dictionary = Substitute.For<IPersistentDictionary>();

        var namePoint = Substitute.For<IPersistentDataPoint>();
        namePoint.GetValue<string>(
                Arg.Any<Type?>(),
                Arg.Any<object?>())
            .Returns(new MayError<IPersistentValue<string>>(exception));

        var point = Substitute.For<IPersistentDataPoint>();

        dictionary["plugin"].Returns(namePoint);

        point.GetOrCreateCollection<IPersistentDictionary>()
            .Returns(dictionary);

        return point;
    }
    
    private static IPersistentList CreatePersistentList(
        params IPersistentDataPoint[] dataPoints)
    {
        var list = Substitute.For<IPersistentList>();
        var items = dataPoints.ToList();

        list.GetEnumerator()
            .Returns(_ => items.GetEnumerator());

        ((IReadOnlyCollection<IPersistentDataPoint>)list)
            .Count.Returns(_ => items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var index = i;
            list[index].Returns(_ => items[index]);
        }

        list.AddNext().Returns(_ =>
        {
            var point = Substitute.For<IPersistentDataPoint>();
            items.Add(point);
            return point;
        });

        list.When(x => x.Clear()).Do(_ => items.Clear());

        return list;
    }

    private static IExceptionHandler CreateBlockingExceptionHandler(Exception stallingException,
        out TaskCompletionSource stallTaskSource)
    {
        var stallingExceptionHandler = Substitute.For<IExceptionHandler>();
        stallTaskSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stallTask = stallTaskSource.Task;
            
        stallingExceptionHandler
            .OnExceptionAsync(stallingException)
            .Returns(async _ =>
            {
                await stallTask;
            });
            
        return stallingExceptionHandler;
    }
}