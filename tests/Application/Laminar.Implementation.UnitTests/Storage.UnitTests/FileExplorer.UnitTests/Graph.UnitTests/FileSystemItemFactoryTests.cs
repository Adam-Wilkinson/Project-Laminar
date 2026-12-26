using Laminar.Contracts.Base;
using Laminar.Contracts.Base.ActionSystem;
using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.FileExplorer.Graph;
using Laminar.Contracts.Storage.FileExplorer.Synchronization;
using Laminar.Contracts.Storage.IO;
using Laminar.Contracts.Storage.PersistentData;
using Laminar.Contracts.Workspaces;
using Laminar.Domain.Notifications;
using Laminar.Domain.ValueObjects;
using Laminar.Implementation.Storage.FileExplorer;
using Laminar.Implementation.Storage.FileExplorer.Graph;
using Microsoft.Extensions.DependencyInjection;

namespace Laminar.Implementation.UnitTests.Storage.UnitTests.FileExplorer.UnitTests.Graph.UnitTests;

public class FileSystemItemFactoryTests
{
    public class CreateFile
    {
        private const string FileName = "File.txt";
        
        [Fact]
        public void ShouldCreateFile()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var data = FileSystemMockFactory.CreateItemData();
            var dataFactory = CreateDataFactory(data);
            var sut = CreateFactory(dataFactory: dataFactory);

            var result = sut.CreateFile(parent, FileName);

            result.Should().BeOfType<FileSystemFile>();
        }

        [Fact]
        public void ShouldInitializePersistentData()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var data = FileSystemMockFactory.CreateItemData();
            var name = ImplementationMockFactory.CreateDataPoint<string>(FileName);
            var isFolder = ImplementationMockFactory.CreateDataPoint<bool>(false);
            data[IFileSystemItemFactory.PersistenceNameKey].Returns(name);
            data[IFileSystemItemFactory.PersistenceIsFolderKey].Returns(isFolder);

            var sut = CreateFactory(dataFactory: CreateDataFactory(data));

            sut.CreateFile(parent, FileName);

            name.Received(1).GetValueOrInitialize(FileName);
            isFolder.Received(1).GetValueOrInitialize(false);
        }
    }

    public class CreateFolder
    {
        private const string FolderName = "Folder";
        
        [Fact]
        public void ShouldCreateFolder()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var data = FileSystemMockFactory.CreateItemData();
            var sut = CreateFactory(dataFactory: CreateDataFactory(data));

            var result = sut.CreateFolder(parent, FolderName);

            result.Should().BeOfType<FileSystemFolder>();
        }

        [Fact]
        public void ShouldInitializePersistentData()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var data = FileSystemMockFactory.CreateItemData();
            var name = ImplementationMockFactory.CreateDataPoint<string>(FolderName);
            var isFolder = ImplementationMockFactory.CreateDataPoint<bool>(true);
            data[IFileSystemItemFactory.PersistenceNameKey].Returns(name);
            data[IFileSystemItemFactory.PersistenceIsFolderKey].Returns(isFolder);

            var sut = CreateFactory(dataFactory: CreateDataFactory(data));

            sut.CreateFolder(parent, FolderName);

            name.Received(1).GetValueOrInitialize(FolderName);
            isFolder.Received(1).GetValueOrInitialize(true);
        }
    }

    public class CreateRootFolder
    {
        private const string RootName = "Root";
        
        [Fact]
        public void ShouldInitializePersistentData()
        {
            var path = FileSystemMockFactory.CreatePath(name: RootName);
            var data = FileSystemMockFactory.CreateItemData();
            var name = ImplementationMockFactory.CreateDataPoint<string>(RootName);
            var isFolder = ImplementationMockFactory.CreateDataPoint<bool>(true);
            data[IFileSystemItemFactory.PersistenceNameKey].Returns(name);
            data[IFileSystemItemFactory.PersistenceIsFolderKey].Returns(isFolder);

            var sut = CreateFactory(dataFactory: CreateDataFactory(data));

            sut.CreateRootFolder(CreateFolderDefinition(path, data));

            name.Received(1).GetValueOrInitialize(RootName);
            isFolder.Received(1).GetValueOrInitialize(true);
        }
    }

    public class CreateFromPersistentData
    {
        [Fact]
        public void ShouldCreateFolderWhenPersistentDataRepresentsFolder()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var persistentData = FileSystemMockFactory.CreateItemData("Folder Name", true);

            var sut = CreateFactory();

            var result = sut.CreateFromPersistentData(parent, persistentData);

            result.Should().BeOfType<FileSystemFolder>();
        }

        [Fact]
        public void ShouldCreateFileWhenPersistentDataRepresentsFile()
        {
            var parent = FileSystemMockFactory.CreateFolder();
            var persistentData = FileSystemMockFactory.CreateItemData("File Name", false);

            var sut = CreateFactory();

            var result = sut.CreateFromPersistentData(parent, persistentData);

            result.Should().BeOfType<FileSystemFile>();
        }
    }

    private static FileSystemItemFactory CreateFactory(IEncodableDataFactory? dataFactory = null)
    {
        return new FileSystemItemFactory(
            CreateServiceProvider(),
            dataFactory ?? CreateDataFactory(FileSystemMockFactory.CreateItemData()));
    }

    private static IServiceProvider CreateServiceProvider()
    {
        var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Substitute.For<IFileResourceFactory>())
            .AddSingleton(Substitute.For<IFileSystem>())
            .AddSingleton(Substitute.For<IFileSystemGraph>())
            .AddSingleton(Substitute.For<IPersistentDataManager>())
            .AddSingleton(Substitute.For<IFileSystemMonitor>())
            .AddSingleton(Substitute.For<IWorkspaceManager>())
            .AddSingleton(Substitute.For<IExceptionHandler>())
            .BuildServiceProvider();

        return provider;
    }

    private static IEncodableDataFactory CreateDataFactory(IPersistentDictionary dictionary)
    {
        var factory = Substitute.For<IEncodableDataFactory>();
        factory.GetEncodableData<IPersistentDictionary>().Returns(dictionary);
        return factory;
    }

    private static IFileSystemFolderDefinition CreateFolderDefinition(FileSystemPath path, IPersistentDictionary data)
    {
        var sut = Substitute.For<IFileSystemFolderDefinition>();
        sut.Path.Returns(path);
        sut.OnRenamed(Arg.Any<FileSystemPath>()).Returns(ModificationDecision.Proceed);
        sut.Data.Returns(data);
        return sut;
    }
}