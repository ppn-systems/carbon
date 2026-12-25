// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;

namespace Carbon.Configuration.Files;

/// <summary>
/// The one way to replace a file: the content is written to a file beside the target and moved into place, so a
/// crash or a failed write leaves the old file or the new one. Disposing without <see cref="Commit"/> drops what was
/// written. Every writer has its own file beside the target, so of two at once the last move wins.
/// </summary>
public sealed class FileReplacement : IDisposable
{
    private const int MoveAttempts = 24;
    private const string Suffix = ".tmp";

    private readonly string _target;
    private readonly string _beside;
    private readonly UnixFileMode? _mode;
    private readonly FileStream _stream;
    private bool _moved;

    private FileReplacement(string target, string beside, UnixFileMode? mode, FileStream stream)
    {
        _target = target;
        _beside = beside;
        _mode = mode;
        _stream = stream;
    }

    /// <summary>Gets the stream that takes the new content.</summary>
    public Stream Stream => _stream;

    /// <summary>Makes the folder of <paramref name="path"/> and a file beside the target.</summary>
    /// <param name="path">The file to replace.</param>
    /// <param name="mode">Permissions of the new file on Linux and macOS; the default ones when <see langword="null"/>.</param>
    /// <exception cref="IOException">The folder or the file cannot be made.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder or the file may not be made.</exception>
    public static FileReplacement Open(string path, UnixFileMode? mode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string target = Path.GetFullPath(path);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        string beside = $"{target}.{Guid.NewGuid():N}{Suffix}";
        FileStreamOptions create = new() { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows() && mode is { } createMode)
        {
            create.UnixCreateMode = createMode;
        }

        return new FileReplacement(target, beside, mode, new FileStream(beside, create));
    }

    /// <summary>Deletes the files beside <paramref name="path"/> that a crash left.</summary>
    /// <param name="path">The file that was being replaced.</param>
    /// <exception cref="IOException">A file left there cannot be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">A file left there may not be deleted.</exception>
    public static void RemoveLeftovers(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string target = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(target)!;
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (string left in Directory.GetFiles(directory, $"{Path.GetFileName(target)}.*{Suffix}"))
        {
            File.Delete(left);
        }
    }

    /// <summary>Puts the new content in the place of the target.</summary>
    /// <exception cref="IOException">The content cannot be written or moved; the target is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The target may not be replaced; it is as it was.</exception>
    public void Commit()
    {
        _stream.Dispose();

        // The permissions at creation pass the umask; these are exact.
        if (!OperatingSystem.IsWindows() && _mode is { } mode)
        {
            File.SetUnixFileMode(_beside, mode);
        }

        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(_beside, _target, overwrite: true);
                _moved = true;
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MoveAttempts - 1)
            {
                // Windows refuses to replace a file that another client moves at the same moment.
                if (attempt < 4)
                {
                    _ = Thread.Yield();
                }
                else
                {
                    Thread.Sleep(Math.Min(attempt, 10));
                }
            }
        }
    }

    /// <summary>Deletes the file beside the target unless it was moved into place.</summary>
    public void Dispose()
    {
        if (_moved)
        {
            return;
        }

        try
        {
            _stream.Dispose();
        }
        finally
        {
            File.Delete(_beside);
        }
    }
}
