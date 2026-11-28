// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using Carbon.Contracts.Config;

namespace Carbon.Configuration.Caching;

/// <summary>
/// <see cref="IConfigCacheStorage"/> that keeps one <c>&lt;name&gt;.json</c> file per document in a directory.
/// Writes go to a temporary file first and are then moved into place, so a crash never leaves a half-written file
/// under the real name (and a corrupt file would be rejected by its hash anyway). Concurrent writers of the same
/// document each use their own temporary file; the last rename wins.
/// </summary>
public sealed class FileSystemConfigCacheStorage : IConfigCacheStorage
{
    private readonly string _directory;

    /// <summary>Initializes a new instance of the <see cref="FileSystemConfigCacheStorage"/> class.</summary>
    /// <param name="directory">Cache directory; created on first write.</param>
    public FileSystemConfigCacheStorage(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    /// <summary>Gets the absolute cache directory.</summary>
    public string Directory => _directory;

    /// <inheritdoc/>
    public bool TryRead(string name, [NotNullWhen(true)] out byte[]? utf8)
    {
        string path = this.PathOf(name);
        try
        {
            utf8 = File.ReadAllBytes(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            utf8 = null;
            return false;
        }
    }

    /// <inheritdoc/>
    public void Write(string name, ReadOnlySpan<byte> utf8)
    {
        string path = this.PathOf(name);
        _ = System.IO.Directory.CreateDirectory(_directory);

        // A unique temp name per write: several clients on one machine may share the cache and save the same document.
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        bool moved = false;
        try
        {
            using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(utf8);
            }

            const int maxAttempts = 24;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    File.Move(temp, path, overwrite: true);
                    moved = true;
                    break;
                }
                catch (Exception ex) when ((ex is UnauthorizedAccessException or IOException) && attempt < maxAttempts - 1)
                {
                    // Windows NTFS denies concurrent overwrite renames onto the same destination with transient sharing/access errors.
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
        finally
        {
            if (!moved && File.Exists(temp))
            {
                try
                {
                    File.Delete(temp);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Best-effort cleanup if the temp file was already removed concurrently.
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Delete(string name)
    {
        string path = this.PathOf(name);
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing cached yet, or another client is concurrently reading/replacing the shared cache file.
        }
    }

    private string PathOf(string name)
    {
        // The name rule ([a-z0-9_-]) rules out separators and "..", so the path cannot leave the directory.
        if (!ConfigDocumentName.IsValid(name))
        {
            throw new ArgumentException($"'{name}' is not a valid config document name.", nameof(name));
        }

        return Path.Combine(_directory, name + ".json");
    }
}
