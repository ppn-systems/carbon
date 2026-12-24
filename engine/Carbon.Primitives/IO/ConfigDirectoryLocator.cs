// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Primitives.IO;

/// <summary>Finds the config folder a process runs with, in a published layout or in the repository.</summary>
public static class ConfigDirectoryLocator
{
    /// <summary>
    /// Searches <paramref name="startDirectory"/> and its ancestors for <c>config</c> (published layout) or
    /// <c>resources/config</c> (repository layout) holding <paramref name="markerFile"/>.
    /// </summary>
    /// <param name="startDirectory">Directory to start from (usually <see cref="AppContext.BaseDirectory"/>).</param>
    /// <param name="markerFile">A file that only the wanted folder holds.</param>
    /// <returns>The config directory, or <see langword="null"/> when none was found.</returns>
    public static string? Find(string startDirectory, string markerFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(markerFile);
        for (DirectoryInfo? dir = new(startDirectory); dir is not null; dir = dir.Parent)
        {
            string published = Path.Combine(dir.FullName, "config");
            if (File.Exists(Path.Combine(published, markerFile)))
            {
                return published;
            }

            string repo = Path.Combine(dir.FullName, "resources", "config");
            if (File.Exists(Path.Combine(repo, markerFile)))
            {
                return repo;
            }
        }

        return null;
    }
}
