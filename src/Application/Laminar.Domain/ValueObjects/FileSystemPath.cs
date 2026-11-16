using System.Runtime.InteropServices;
using System.Transactions;

namespace Laminar.Domain.ValueObjects;

/// <summary>
/// Utility struct for managing paths. Does not reflect the file system, just simplifies the managing of absolute path strings
/// </summary>
/// <param name="absolutePath">The absolute path that is being manipulated</param>
public readonly struct FileSystemPath(string absolutePath) : IEquatable<FileSystemPath>, IComparable<FileSystemPath>
{
    public static readonly StringComparison RuntimeStringComparison = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;
    
    public static readonly StringComparer RuntimeStringComparer = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly string _path = (string.IsNullOrEmpty(Path.GetFileName(absolutePath))
        ? Path.GetDirectoryName(absolutePath)
        : absolutePath) ?? throw new ArgumentNullException(nameof(absolutePath));

    public bool IsAncestorOf(FileSystemPath other) 
        => other._path.Length > _path.Length && other._path.StartsWith(_path, RuntimeStringComparison) &&
           (other._path[_path.Length] == Path.DirectorySeparatorChar 
            || other._path[_path.Length] == Path.AltDirectorySeparatorChar);
    
    public FileSystemPath ChildPath(string childName) => new(Path.Join(_path, childName));

    public FileSystemPath? Parent => Path.GetDirectoryName(_path) is { } parent && !string.IsNullOrWhiteSpace(parent) ? new(parent) : null;

    public string NameAndExtension => Path.GetFileName(_path);
    
    public string[] SplitAfter(FileSystemPath relativeTo) 
        => Path.GetRelativePath(relativeTo._path, _path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    
    public override string ToString() => _path;

    public bool Equals(FileSystemPath other) => string.Equals(_path, other._path, RuntimeStringComparison);

    public override bool Equals(object? obj)
    {
        return obj is FileSystemPath other && Equals(other);
    }

    public override int GetHashCode() => RuntimeStringComparer.GetHashCode(_path);

    public static bool operator ==(FileSystemPath left, FileSystemPath right) => left.Equals(right);
    public static bool operator !=(FileSystemPath left, FileSystemPath right) => !left.Equals(right);
    
    public static implicit operator FileSystemPath(string path) => new(path);
    
    public static implicit operator string(FileSystemPath path) => path.ToString();

    public int CompareTo(FileSystemPath other)
    {
        char s1 = Path.DirectorySeparatorChar, s2 = Path.AltDirectorySeparatorChar;
        string left = _path, right = other._path;
        
        while (true)
        {
            int li = left.IndexOfAny(s1, s2);
            int ri = right.IndexOfAny(s1, s2);

            int cmp = string.Compare(
                li < 0 ? left : left[..li],
                ri < 0 ? right : right[..ri],
                RuntimeStringComparison);
            if (cmp != 0) return cmp;

            // Equal so far: the shorter path (the ancestor) sorts first.
            if (li < 0 || ri < 0)
                return (li < 0 ? 0 : 1) - (ri < 0 ? 0 : 1);

            left = left[(li + 1)..];
            right = right[(ri + 1)..];
        }
    }
}

public sealed class FileSystemPathComparer : IComparer<FileSystemPath>
{
    public static readonly FileSystemPathComparer Instance = new();

    public int Compare(FileSystemPath x, FileSystemPath y) => x.CompareTo(y);
}