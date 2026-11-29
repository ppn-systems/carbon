// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Walks application base and working directory ancestors to locate files or directories under <c>resources/</c>.
/// </summary>
public static class ResourcePathLocator
{
    /// <summary>
    /// Searches <see cref="AppContext.BaseDirectory"/>, <see cref="Directory.GetCurrentDirectory()"/>, and their
    /// ancestors for a directory under <c>resources/</c>.
    /// </summary>
    /// <param name="markerFile">Optional required file inside the directory, or <see langword="null"/> if directory existence suffices.</param>
    /// <param name="subPaths">Path segments under <c>resources/</c>.</param>
    /// <returns>The matching directory path, or <see langword="null"/> when not found.</returns>
    public static string? TryFindDirectory(string? markerFile, params string[] subPaths)
    {
        ArgumentNullException.ThrowIfNull(subPaths);
        return TryFind(
            candidate =>
            {
                if (!Directory.Exists(candidate))
                {
                    return null;
                }

                return string.IsNullOrEmpty(markerFile) || File.Exists(Path.Combine(candidate, markerFile))
                    ? candidate
                    : null;
            },
            subPaths);
    }

    /// <summary>
    /// Searches <see cref="AppContext.BaseDirectory"/>, <see cref="Directory.GetCurrentDirectory()"/>, and their
    /// ancestors for a file under <c>resources/</c>.
    /// </summary>
    /// <param name="subPaths">Path segments under <c>resources/</c>, ending with the file name.</param>
    /// <returns>The matching file path, or <see langword="null"/> when not found.</returns>
    public static string? TryFindFile(params string[] subPaths)
    {
        ArgumentNullException.ThrowIfNull(subPaths);
        return TryFind(candidate => File.Exists(candidate) ? candidate : null, subPaths);
    }

    /// <summary>
    /// Walks <see cref="AppContext.BaseDirectory"/>, <see cref="Directory.GetCurrentDirectory()"/>, and their
    /// ancestors, invoking <paramref name="match"/> on each candidate <c>resources/...</c> path.
    /// </summary>
    /// <param name="match">Callback returning the resolved path when a candidate matches, or <see langword="null"/> to continue walking.</param>
    /// <param name="subPaths">Path segments under <c>resources/</c>.</param>
    /// <returns>The first non-null path returned by <paramref name="match"/>, or <see langword="null"/>.</returns>
    public static string? TryFind(Func<string, string?> match, params string[] subPaths)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(subPaths);

        string[] roots = [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
        for (int i = 0; i < roots.Length; i++)
        {
            for (DirectoryInfo? cursor = new(roots[i]); cursor is not null; cursor = cursor.Parent)
            {
                string candidate = Path.Combine(cursor.FullName, "resources");
                for (int s = 0; s < subPaths.Length; s++)
                {
                    candidate = Path.Combine(candidate, subPaths[s]);
                }

                if (match(candidate) is { } resolved)
                {
                    return resolved;
                }
            }
        }

        return null;
    }
}
