using System.Text;

namespace CctvTray.Core.Motion;

/// <summary><see cref="IMotionFileSystem"/> auf dem echten Dateisystem.</summary>
public sealed class PhysicalMotionFileSystem : IMotionFileSystem
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc />
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc />
    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
        File.ReadAllTextAsync(path, Utf8, cancellationToken);

    /// <inheritdoc />
    public Task AppendAllTextAsync(string path, string text, CancellationToken cancellationToken)
    {
        EnsureDirectory(path);
        return File.AppendAllTextAsync(path, text, Utf8, cancellationToken);
    }

    /// <inheritdoc />
    public Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken)
    {
        EnsureDirectory(path);
        return File.WriteAllTextAsync(path, text, Utf8, cancellationToken);
    }

    /// <inheritdoc />
    public void Move(string source, string target) => File.Move(source, target, overwrite: true);

    /// <inheritdoc />
    public void Delete(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is null || !Directory.Exists(directory))
        {
            return;
        }

        File.Delete(path);
        if (!Directory.EnumerateFileSystemEntries(directory).Any())
        {
            Directory.Delete(directory);
        }
    }

    /// <inheritdoc />
    public long GetFileSize(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? info.Length : 0;
    }

    private static void EnsureDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
