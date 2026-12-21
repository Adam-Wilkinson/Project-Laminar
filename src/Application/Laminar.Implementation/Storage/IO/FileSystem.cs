using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Laminar.Contracts.Storage.IO;
using Laminar.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Laminar.Implementation.Storage.IO;

internal partial class FileSystem(ILogger<IFileSystem> fileSystemLogger, ILogger<FileContents> fileLogger) : IFileSystem
{
    public bool Exists(FileSystemPath path) 
        => Directory.Exists(path.ToString()) || File.Exists(path.ToString());
    
    public bool IsDirectory(FileSystemPath path) 
        => Exists(path) 
            ? File.GetAttributes(path.ToString()).HasFlag(FileAttributes.Directory)
            : string.IsNullOrWhiteSpace(Path.GetExtension(path));

    public string GetNameWithoutExtension(FileSystemPath path)
        => IsDirectory(path) ? path.NameAndExtension : Path.GetFileNameWithoutExtension(path);
    
    public string GetExtension(FileSystemPath path) 
        => IsDirectory(path) ? "" : Path.GetExtension(path.ToString());

    public Task ExtractZipToDirectoryAsync(Stream zipStream, FileSystemPath path, CancellationToken cancellationToken = default)
        => ZipFile.ExtractToDirectoryAsync(zipStream, path, cancellationToken);

    public void Delete(FileSystemPath path) 
    {
        if (IsDirectory(path))
        {
            Directory.Delete(path.ToString());
        }
        else
        {
            File.Delete(path.ToString());
        }
    }

    public IEnumerable<FileSystemPath> EnumerateChildren(FileSystemPath path) 
        => Directory.GetFileSystemEntries(path.ToString()).Select(x => new FileSystemPath(x));
    
    public IEnumerable<FileSystemPath> EnumerateChildren(FileSystemPath path, string filter) 
        => Directory.GetFileSystemEntries(path.ToString(), filter).Select(x => new FileSystemPath(x));
    
    public void Move(FileSystemPath sourcePath, FileSystemPath destPath) 
    {
        LogFileSystemMove(fileSystemLogger, sourcePath, destPath);
        if (!Exists(sourcePath))
        {
            throw new InvalidOperationException("Attempt to move a storage item that does not exist");
        }

        if (IsDirectory(sourcePath))
        {
            Directory.Move(sourcePath.ToString(), destPath.ToString());
        }
        else
        {
            File.Move(sourcePath.ToString(), destPath.ToString());            
        }
    }

    public bool OpenInSystemFileBrowser(FileSystemPath path)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", path.ToString()));
            return true;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            Process.Start("mimeopen", path.ToString());
            return true;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Process.Start("open", $"-R \"{path}\"");
            return true;
        }
        
        return false;
    }
    
    public IFileWatcher GetFileWatcher(FileSystemPath path, string filter = "") 
        => string.IsNullOrEmpty(filter) ? new FileWatcher(path.ToString()) : new FileWatcher(path.ToString(), filter);

    public IFileStream CreateFile(FileSystemPath path) => FileStream.Create(path);

    public IFileWaiter GetFileWaiter(FileSystemPath path, TimeSpan? waitWarningDuration = null) => new FileWaiter(path, waitWarningDuration, this);
    
    public IFileContents GetFileContents(FileSystemPath path) => new FileContents(this, path, fileLogger);
    
    public Task WriteBytes(FileSystemPath path, byte[] bytes, CancellationToken cancellationToken = default) 
        => File.WriteAllBytesAsync(path.ToString(), bytes, cancellationToken);

    public Task<byte[]> ReadBytesAsync(FileSystemPath path, CancellationToken cancellationToken = default) 
        => File.ReadAllBytesAsync(path.ToString(), cancellationToken);

    public Stream OpenRead(FileSystemPath path) => File.OpenRead(path);

    public byte[] ReadBytes(FileSystemPath path) => File.ReadAllBytes(path.ToString());

    public long GetFileSize(FileSystemPath path)
        => new FileInfo(path.ToString()).Length;

    public void CreateDirectory(FileSystemPath path) 
        => Directory.CreateDirectory(path.ToString());

    [LoggerMessage(LogLevel.Trace, "Moving an item from '{sourcePath}' to '{destPath}'")]
    static partial void LogFileSystemMove(ILogger<IFileSystem> fileSystemLogger, FileSystemPath sourcePath, FileSystemPath destPath);
}