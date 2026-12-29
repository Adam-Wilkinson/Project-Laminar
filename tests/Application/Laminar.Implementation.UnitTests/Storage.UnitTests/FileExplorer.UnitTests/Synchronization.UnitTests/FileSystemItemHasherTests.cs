using Laminar.Contracts.Storage.FileExplorer;
using Laminar.Contracts.Storage.IO;
using Laminar.Domain.Observables.Collections;
using Laminar.Implementation.Storage.FileExplorer.Synchronization;

namespace Laminar.Implementation.UnitTests.Storage.UnitTests.FileExplorer.UnitTests.Synchronization.UnitTests;

public class FileSystemItemHasherTests
{
    public class TryHashItem
    {
        [Fact]
        public void ShouldHashFile()
        {
            var (file, _) = FileSystemMockFactory.CreateFile();
            file.SizeOnDisk.Returns(100);

            var sut = CreateHasher();

            var result = sut.TryHashItem(file, null, out var hash);

            result.Should().BeTrue();
            hash.Should().NotBe(-1);
        }

        [Fact]
        public void ShouldUsePathOverrideWhenHashingFile()
        {
            var (file, _) = FileSystemMockFactory.CreateFile();
            var originalPath = file.Path;
            var overridePath = FileSystemMockFactory.CreatePath();

            file.SizeOnDisk.Returns(100);
            file.Path.Returns(originalPath);

            var sut = CreateHasher();

            sut.TryHashItem(file, null, out var originalHash);
            sut.TryHashItem(file, overridePath, out var overriddenHash);

            overriddenHash.Should().NotBe(originalHash);
        }

        [Fact]
        public void ShouldChangeHashWhenFileSizeChanges()
        {
            var (first, _) = FileSystemMockFactory.CreateFile();
            var (second, _) = FileSystemMockFactory.CreateFile();

            first.SizeOnDisk.Returns(100);
            second.SizeOnDisk.Returns(200);

            var sut = CreateHasher();

            sut.TryHashItem(first, null, out var firstHash);
            sut.TryHashItem(second, null, out var secondHash);

            secondHash.Should().NotBe(firstHash);
        }

        [Fact]
        public void ShouldHashLoadedFolder()
        {
            var folder = FileSystemMockFactory.CreateFolder();

            var sut = CreateHasher();

            var result = sut.TryHashItem(folder, null, out var hash);

            result.Should().BeTrue();
            hash.Should().NotBe(-1);
        }

        [Fact]
        public void ShouldNotHashUnloadedFolder()
        {
            var folder = FileSystemMockFactory.CreateFolder();
            folder.Contents.Returns((IReadOnlyObservableList<IFileSystemItem>?)null);

            var sut = CreateHasher();

            var result = sut.TryHashItem(folder, null, out var hash);

            result.Should().BeFalse();
            hash.Should().Be(-1);
        }

        [Fact]
        public void ShouldChangeHashWhenFolderContentsChange()
        {
            var (child, _) = FileSystemMockFactory.CreateFile();
            child.SizeOnDisk.Returns(100);

            var firstFolder = FileSystemMockFactory.CreateFolder(contents: []);
            var secondFolder = FileSystemMockFactory.CreateFolder(contents: [child]);

            var sut = CreateHasher();

            sut.TryHashItem(firstFolder, null, out var firstHash);
            sut.TryHashItem(secondFolder, null, out var secondHash);

            secondHash.Should().NotBe(firstHash);
        }

        [Fact]
        public void ShouldNotDependOnFolderChildOrder()
        {
            var (first, _) = FileSystemMockFactory.CreateFile();
            first.SizeOnDisk.Returns(100);

            var (second, _) = FileSystemMockFactory.CreateFile();
            second.SizeOnDisk.Returns(200);

            var folderPath = FileSystemMockFactory.CreatePath();
            var firstFolder = FileSystemMockFactory.CreateFolder(path: folderPath, contents: [first, second]);
            var secondFolder = FileSystemMockFactory.CreateFolder(path: folderPath, contents: [second, first]);

            var sut = CreateHasher();

            sut.TryHashItem(firstFolder, null, out var firstHash);
            sut.TryHashItem(secondFolder, null, out var secondHash);

            secondHash.Should().Be(firstHash);
        }
    }

    public class HashFromPath
    {
        [Fact]
        public void ShouldHashFileFromPath()
        {
            var path = FileSystemMockFactory.CreatePath();
            var fileSystem = CreateFileSystem();

            fileSystem.IsDirectory(path).Returns(false);

            fileSystem.GetFileSize(path).Returns(100);

            var sut = CreateHasher(fileSystem);

            var hash = sut.HashFromPath(path);

            hash.Should().NotBe(-1);
        }

        [Fact]
        public void ShouldHashFolderFromPath()
        {
            var path = FileSystemMockFactory.CreatePath();
            var childPath = FileSystemMockFactory.CreatePath(path);
            var fileSystem = CreateFileSystem();
            fileSystem.IsDirectory(path).Returns(true);
            fileSystem.EnumerateChildren(path).Returns([childPath]);
            fileSystem.IsDirectory(childPath).Returns(false);
            fileSystem.GetFileSize(childPath).Returns(100);

            var sut = CreateHasher(fileSystem);

            var hash = sut.HashFromPath(path);

            hash.Should().NotBe(-1);
        }

        [Fact]
        public void ShouldUseFileMetadataWhenHashingFromPath()
        {
            var path = FileSystemMockFactory.CreatePath();
            var fileSystem = CreateFileSystem();

            fileSystem.IsDirectory(path).Returns(false);

            fileSystem.GetFileSize(path).Returns(100);

            var sut = CreateHasher(fileSystem);

            var firstHash = sut.HashFromPath(path);

            fileSystem.GetFileSize(path).Returns(200);

            var secondHash = sut.HashFromPath(path);

            secondHash.Should().NotBe(firstHash);
        }
    }

    private static FileSystemItemHasher CreateHasher(
        IFileSystem? fileSystem = null)
    {
        return new FileSystemItemHasher(
            fileSystem ?? CreateFileSystem());
    }

    private static IFileSystem CreateFileSystem()
    {
        return Substitute.For<IFileSystem>();
    }
}