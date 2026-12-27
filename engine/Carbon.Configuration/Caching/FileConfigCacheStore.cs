// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Carbon.Configuration.Files;
using Carbon.Contracts.Config.Documents;

namespace Carbon.Configuration.Caching;

/// <summary>
/// <see cref="IConfigCacheStore"/> that keeps one <c>&lt;name&gt;.json</c> file per document in a directory.
/// Each write is a <see cref="FileReplacement"/>: several clients on one machine may share the cache and save the
/// same document.
/// </summary>
public sealed class FileConfigCacheStore : IConfigCacheStore
{
    private readonly string _directory;

    /// <summary>Initializes a new instance of the <see cref="FileConfigCacheStore"/> class.</summary>
    /// <param name="directory">Cache directory; created on first write.</param>
    public FileConfigCacheStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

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
        using FileReplacement replacement = FileReplacement.Open(this.PathOf(name));
        replacement.Stream.Write(utf8);
        replacement.Commit();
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
