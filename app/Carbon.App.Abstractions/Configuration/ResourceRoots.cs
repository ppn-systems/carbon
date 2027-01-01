// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.App.Abstractions.Configuration;

/// <summary>
/// The places where <c>resources/</c> may lie, in the order they are searched. The machine makes the list and hands it to
/// what loads. Each root is searched with its ancestors, and each resource takes the first place that holds it.
/// </summary>
public sealed class ResourceRoots
{
    private readonly string[] _roots;

    /// <summary>Initializes a new instance of the <see cref="ResourceRoots"/> class.</summary>
    /// <param name="roots">Full paths of folders, the first searched first.</param>
    public ResourceRoots(params ReadOnlySpan<string> roots)
    {
        _roots = roots.ToArray();
        foreach (string root in _roots)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(root, nameof(roots));
        }
    }

    /// <summary>Gets the roots in search order.</summary>
    public IReadOnlyList<string> Roots => _roots;

    /// <summary>Searches for a directory under <c>resources/</c>.</summary>
    /// <param name="markerFile">A file the directory must hold, or <see langword="null"/> when the directory is enough.</param>
    /// <param name="subPaths">Path segments under <c>resources/</c>.</param>
    /// <returns>The directory path, or <see langword="null"/> when not found.</returns>
    public string? TryFindDirectory(string? markerFile, params string[] subPaths) =>
        this.TryFind(
            candidate => Directory.Exists(candidate) && (string.IsNullOrEmpty(markerFile) || File.Exists(Path.Combine(candidate, markerFile)))
                ? candidate
                : null,
            subPaths);

    /// <summary>Searches for a file under <c>resources/</c>.</summary>
    /// <param name="subPaths">Path segments under <c>resources/</c>, ending with the file name.</param>
    /// <returns>The file path, or <see langword="null"/> when not found.</returns>
    public string? TryFindFile(params string[] subPaths) => this.TryFind(static candidate => File.Exists(candidate) ? candidate : null, subPaths);

    /// <summary>Calls <paramref name="match"/> on each candidate <c>resources/...</c> path until one matches.</summary>
    /// <param name="match">Returns the path when the candidate matches, or <see langword="null"/> to go on.</param>
    /// <param name="subPaths">Path segments under <c>resources/</c>.</param>
    /// <returns>The first match, or <see langword="null"/>.</returns>
    public string? TryFind(Func<string, string?> match, params string[] subPaths)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(subPaths);

        foreach (string root in _roots)
        {
            for (DirectoryInfo? cursor = new(root); cursor is not null; cursor = cursor.Parent)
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
